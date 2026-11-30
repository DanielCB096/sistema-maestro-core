using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SistemaMaestro.Core.Licensing;

/// <summary>
/// Firma y verifica licencias offline con RSA-PSS/SHA-256. La llave privada
/// vive solo en la máquina del proveedor; el producto lleva la pública.
/// Acepta el formato canónico y los nombres en español de POSale.
/// </summary>
public static class LicenseCodec
{
    public const string Format = "sml-license-v1";

    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    private static readonly JsonSerializerOptions EnvelopeOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static string Create(LicensePayload license, string privateKeyPem)
    {
        ArgumentNullException.ThrowIfNull(license);
        ValidateOrThrow(license);

        var payload = JsonSerializer.SerializeToUtf8Bytes(license, PayloadOptions);
        return SignBytes(payload, privateKeyPem);
    }

    /// <summary>
    /// Firma un payload ya serializado. Sirve para migrar licencias existentes
    /// o para herramientas que construyen su propio JSON.
    /// </summary>
    public static string CreateFromJson(string payloadJson, string privateKeyPem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadJson);
        using var document = JsonDocument.Parse(payloadJson);
        if (!TryMap(document.RootElement, out _, out var error))
        {
            throw new ArgumentException(error, nameof(payloadJson));
        }

        return SignBytes(Encoding.UTF8.GetBytes(payloadJson), privateKeyPem);
    }

    public static LicenseVerification Verify(string content, string publicKeyPem, string expectedProduct)
    {
        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(publicKeyPem))
        {
            return new LicenseVerification(false, null, "Falta el archivo o la llave pública.");
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<LicenseEnvelope>(content, EnvelopeOptions);
            var signatureBase64 = envelope?.Signature;
            if (string.IsNullOrWhiteSpace(signatureBase64)) signatureBase64 = envelope?.Firma;
            if (envelope is null ||
                string.IsNullOrWhiteSpace(envelope.Payload) ||
                string.IsNullOrWhiteSpace(signatureBase64))
            {
                return new LicenseVerification(false, null, "El archivo de licencia está incompleto.");
            }

            var payloadBytes = Convert.FromBase64String(envelope.Payload);
            var signature = Convert.FromBase64String(signatureBase64);

            using var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
            if (!rsa.VerifyData(payloadBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
            {
                return new LicenseVerification(false, null, "La firma de la licencia no es válida.");
            }

            using var document = JsonDocument.Parse(payloadBytes);
            if (!TryMap(document.RootElement, out var license, out var error))
            {
                return new LicenseVerification(false, null, error);
            }

            if (!string.Equals(license!.Product, expectedProduct, StringComparison.OrdinalIgnoreCase))
            {
                return new LicenseVerification(
                    false,
                    null,
                    $"La licencia es para \"{license.Product}\", no para \"{expectedProduct}\".");
            }

            return new LicenseVerification(true, license, string.Empty);
        }
        catch (JsonException)
        {
            return new LicenseVerification(false, null, "El archivo no tiene formato de licencia.");
        }
        catch (FormatException)
        {
            return new LicenseVerification(false, null, "El archivo de licencia está dañado.");
        }
        catch (CryptographicException)
        {
            return new LicenseVerification(false, null, "No se pudo validar la firma de la licencia.");
        }
    }

    public static void ValidateOrThrow(LicensePayload license)
    {
        license.Product = license.Product.Trim();
        license.Customer = license.Customer.Trim();
        license.LicenseId = license.LicenseId.Trim();
        license.Type = string.IsNullOrWhiteSpace(license.Type) ? "perpetual" : license.Type.Trim();

        if (license.Version <= 0) throw new ArgumentException("La versión debe ser mayor a cero.");
        if (string.IsNullOrWhiteSpace(license.Product)) throw new ArgumentException("La licencia requiere un producto.");
        if (string.IsNullOrWhiteSpace(license.Customer)) throw new ArgumentException("La licencia requiere un cliente.");
        if (string.IsNullOrWhiteSpace(license.LicenseId)) throw new ArgumentException("La licencia requiere un folio.");
        if (license.Seats <= 0) throw new ArgumentException("La licencia debe permitir al menos un puesto.");
    }

    private static string SignBytes(byte[] payload, string privateKeyPem)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        var signature = rsa.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

        var firma = Convert.ToBase64String(signature);
        return JsonSerializer.Serialize(new LicenseEnvelope
        {
            Payload = Convert.ToBase64String(payload),
            Signature = firma,
            Firma = firma,
        }, EnvelopeOptions);
    }

    private static bool TryMap(JsonElement root, out LicensePayload? license, out string error)
    {
        license = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "El contenido de la licencia no es un objeto.";
            return false;
        }

        var product = Text(root, "product", "producto");
        var customer = Text(root, "customer", "cliente");
        var licenseId = Text(root, "licenseId", "licenciaId");
        var issued = Date(root, "issued", "emitida") ?? DateOnly.FromDateTime(DateTime.Today);
        var supportUntil = Date(root, "supportUntil", "soporteHasta");
        var type = Text(root, "type", "tipo") ?? "perpetual";
        var seats = Integer(root, "seats", "cajas") ?? 1;
        var version = Integer(root, "version") ?? 1;

        if (string.IsNullOrWhiteSpace(product)) { error = "La licencia no indica el producto."; return false; }
        if (string.IsNullOrWhiteSpace(customer)) { error = "La licencia no tiene cliente."; return false; }
        if (string.IsNullOrWhiteSpace(licenseId)) { error = "La licencia no tiene folio."; return false; }
        if (seats <= 0) { error = "La licencia debe permitir al menos un puesto."; return false; }

        license = new LicensePayload
        {
            Version = version,
            Product = product.Trim(),
            Customer = customer.Trim(),
            LicenseId = licenseId.Trim(),
            Issued = issued,
            Type = type.Trim(),
            Seats = seats,
            SupportUntil = supportUntil,
            Features = Features(root),
            Notes = Text(root, "notes", "notas") ?? string.Empty,
        };
        return true;
    }

    private static string? Text(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        return null;
    }

    private static int? Integer(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(root, name, out var value)) continue;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) return number;
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out number)) return number;
        }
        return null;
    }

    private static DateOnly? Date(JsonElement root, params string[] names)
    {
        var text = Text(root, names);
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            return DateOnly.FromDateTime(value.DateTime);
        return null;
    }

    private static List<string> Features(JsonElement root)
    {
        if (!TryGet(root, "features", out var value) && !TryGet(root, "caracteristicas", out value))
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()!.Trim())
                .Where(x => x.Length > 0)
                .ToList();
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return (value.GetString() ?? string.Empty)
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        return [];
    }

    private static bool TryGet(JsonElement root, string name, out JsonElement value)
    {
        if (root.TryGetProperty(name, out value)) return true;
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }
        value = default;
        return false;
    }
}
