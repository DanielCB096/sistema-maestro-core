using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SistemaMaestro.Core.Updates;

/// <summary>
/// Firma y verifica manifiestos de versión. Misma mecánica que las licencias:
/// RSA-PSS/SHA-256, payload base64 y firma base64.
/// </summary>
public static partial class ManifestCodec
{
    public const string Format = "sml-manifest-v1";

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

    public static string Create(VersionManifest manifest, string privateKeyPem)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ValidateOrThrow(manifest);

        var payload = JsonSerializer.SerializeToUtf8Bytes(manifest, PayloadOptions);
        return SignBytes(payload, privateKeyPem);
    }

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

    public static ManifestVerification Verify(string content, string publicKeyPem, string expectedProduct)
    {
        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(publicKeyPem))
        {
            return new ManifestVerification(false, null, "Falta el manifiesto o la llave pública.");
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<ManifestEnvelope>(content, EnvelopeOptions);
            if (envelope is null ||
                string.IsNullOrWhiteSpace(envelope.Payload) ||
                string.IsNullOrWhiteSpace(envelope.Signature))
            {
                return new ManifestVerification(false, null, "El manifiesto está incompleto.");
            }

            var payloadBytes = Convert.FromBase64String(envelope.Payload);
            var signature = Convert.FromBase64String(envelope.Signature);

            using var rsa = RSA.Create();
            rsa.ImportFromPem(publicKeyPem);
            if (!rsa.VerifyData(payloadBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
            {
                return new ManifestVerification(false, null, "La firma del manifiesto no es válida.");
            }

            using var document = JsonDocument.Parse(payloadBytes);
            if (!TryMap(document.RootElement, out var manifest, out var error))
            {
                return new ManifestVerification(false, null, error);
            }

            if (!string.Equals(manifest!.Product, expectedProduct, StringComparison.OrdinalIgnoreCase))
            {
                return new ManifestVerification(
                    false,
                    null,
                    $"El manifiesto es para \"{manifest.Product}\", no para \"{expectedProduct}\".");
            }

            return new ManifestVerification(true, manifest, string.Empty);
        }
        catch (JsonException)
        {
            return new ManifestVerification(false, null, "El archivo no tiene formato de manifiesto.");
        }
        catch (FormatException)
        {
            return new ManifestVerification(false, null, "El manifiesto está dañado.");
        }
        catch (CryptographicException)
        {
            return new ManifestVerification(false, null, "No se pudo validar la firma del manifiesto.");
        }
    }

    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static void ValidateOrThrow(VersionManifest manifest)
    {
        manifest.Product = manifest.Product.Trim();
        manifest.AppVersion = manifest.AppVersion.Trim();
        manifest.PackageUrl = manifest.PackageUrl.Trim();
        manifest.Sha256 = manifest.Sha256.Trim().ToLowerInvariant();
        manifest.Channel = string.IsNullOrWhiteSpace(manifest.Channel) ? "stable" : manifest.Channel.Trim();

        if (manifest.Version <= 0) throw new ArgumentException("La versión del manifiesto debe ser mayor a cero.");
        if (string.IsNullOrWhiteSpace(manifest.Product)) throw new ArgumentException("El manifiesto requiere un producto.");
        if (!VersionRegex().IsMatch(manifest.AppVersion))
            throw new ArgumentException("La versión de la app debe tener formato semver (ej. 1.2.3).");
        if (manifest.SchemaVersion < 0) throw new ArgumentException("La versión de esquema no puede ser negativa.");
        if (string.IsNullOrWhiteSpace(manifest.PackageUrl))
            throw new ArgumentException("El manifiesto requiere la URL o ruta del paquete.");
        if (!Sha256Regex().IsMatch(manifest.Sha256))
            throw new ArgumentException("El SHA-256 debe tener 64 caracteres hexadecimales.");
    }

    private static string SignBytes(byte[] payload, string privateKeyPem)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        var signature = rsa.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

        return JsonSerializer.Serialize(new ManifestEnvelope
        {
            Payload = Convert.ToBase64String(payload),
            Signature = Convert.ToBase64String(signature),
        }, EnvelopeOptions);
    }

    private static bool TryMap(JsonElement root, out VersionManifest? manifest, out string error)
    {
        manifest = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "El contenido del manifiesto no es un objeto.";
            return false;
        }

        var product = Text(root, "product", "producto");
        var appVersion = Text(root, "appVersion", "versionApp");
        var packageUrl = Text(root, "packageUrl", "urlPaquete");
        var sha = Text(root, "sha256", "hash");
        var channel = Text(root, "channel", "canal") ?? "stable";
        var notes = Text(root, "notes", "notas") ?? string.Empty;
        var schema = Integer(root, "schemaVersion", "versionEsquema") ?? 0;
        var formatVersion = Integer(root, "version") ?? 1;
        var released = Date(root, "releasedAt", "publicado") ?? DateOnly.FromDateTime(DateTime.Today);

        if (string.IsNullOrWhiteSpace(product)) { error = "El manifiesto no indica el producto."; return false; }
        if (string.IsNullOrWhiteSpace(appVersion)) { error = "El manifiesto no indica la versión."; return false; }
        if (!VersionRegex().IsMatch(appVersion.Trim())) { error = "La versión no tiene formato semver."; return false; }
        if (string.IsNullOrWhiteSpace(packageUrl)) { error = "El manifiesto no tiene paquete."; return false; }
        if (string.IsNullOrWhiteSpace(sha) || !Sha256Regex().IsMatch(sha.Trim()))
        {
            error = "El manifiesto no tiene un SHA-256 válido.";
            return false;
        }

        manifest = new VersionManifest
        {
            Version = formatVersion,
            Product = product.Trim(),
            AppVersion = appVersion.Trim(),
            SchemaVersion = schema,
            ReleasedAt = released,
            PackageUrl = packageUrl.Trim(),
            Sha256 = sha.Trim().ToLowerInvariant(),
            Channel = channel.Trim(),
            Notes = notes,
        };
        return true;
    }

    private static string? Text(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.String)
                return value.GetString();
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
        return DateOnly.TryParse(text, out var date) ? date : null;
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

    [GeneratedRegex(@"^\d+\.\d+\.\d+([-.][0-9A-Za-z.-]+)?$")]
    private static partial Regex VersionRegex();

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256Regex();
}
