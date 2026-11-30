using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SistemaMaestro.Core.Health;

/// <summary>
/// Lee y escribe el reporte de salud. No accede a la base ni a la red: el
/// producto calcula su estado y este contrato lo hace legible para soporte.
/// </summary>
public static class HealthCodec
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static string Create(HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        ValidateOrThrow(report);
        return JsonSerializer.Serialize(report, Options);
    }

    public static HealthVerification Read(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return new HealthVerification(false, null, "El reporte está vacío.");
        }

        try
        {
            var report = JsonSerializer.Deserialize<HealthReport>(content, Options);
            if (report is null)
            {
                return new HealthVerification(false, null, "El reporte no se pudo leer.");
            }

            var error = Validate(report);
            return error is null
                ? new HealthVerification(true, report, string.Empty)
                : new HealthVerification(false, null, error);
        }
        catch (JsonException)
        {
            return new HealthVerification(false, null, "El reporte no tiene JSON válido.");
        }
    }

    public static HealthVerification ReadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new HealthVerification(false, null, "No existe el reporte de salud.");
        }
        return Read(File.ReadAllText(path));
    }

    public static BackupSummary DescribeBackup(
        string path,
        bool verified,
        DateTimeOffset? createdAt = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException("No existe el respaldo indicado.", path);
        }

        var info = new FileInfo(path);
        return new BackupSummary
        {
            Path = info.FullName,
            Bytes = info.Length,
            Sha256 = ComputeSha256(info.FullName),
            Verified = verified,
            CreatedAt = createdAt ?? info.LastWriteTime,
        };
    }

    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static void ValidateOrThrow(HealthReport report)
    {
        var error = Validate(report);
        if (error is not null) throw new ArgumentException(error, nameof(report));
    }

    public static string? Validate(HealthReport report)
    {
        if (report.Version <= 0) return "La versión del reporte debe ser mayor a cero.";
        if (string.IsNullOrWhiteSpace(report.Product)) return "El reporte no indica el producto.";
        if (string.IsNullOrWhiteSpace(report.AppVersion)) return "El reporte no indica la versión de la app.";
        if (report.SchemaVersion < 0) return "La versión de esquema no puede ser negativa.";
        if (report.GeneratedAt == default) return "El reporte no indica cuándo se generó.";
        if (report.Warnings is null) return "Las advertencias deben ser una lista.";
        if (report.LastBackup is { Sha256.Length: > 0 } backup &&
            !Sha256Regex.IsMatch(backup.Sha256))
        {
            return "El SHA-256 del respaldo no es válido.";
        }
        return null;
    }

    private static readonly Regex Sha256Regex =
        new("^[0-9a-fA-F]{64}$", RegexOptions.Compiled);
}
