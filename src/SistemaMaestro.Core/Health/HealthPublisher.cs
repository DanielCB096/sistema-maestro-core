namespace SistemaMaestro.Core.Health;

public sealed record HealthPublishResult(bool Ok, string Path, string Error);

/// <summary>
/// Publica una copia del reporte en la carpeta común que lee el panel del dueño.
/// Si el equipo no permite escribir, el producto sigue funcionando: el panel
/// mostrará "sin información" en vez de un falso verde.
/// </summary>
public static class HealthPublisher
{
    public static string DefaultDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "SistemaMaestro",
            "health");

    public static HealthPublishResult Publish(HealthReport report, string? directory = null)
    {
        try
        {
            HealthCodec.ValidateOrThrow(report);
            var targetDirectory = string.IsNullOrWhiteSpace(directory) ? DefaultDirectory : directory;
            Directory.CreateDirectory(targetDirectory);

            var safeProduct = new string(report.Product
                .Where(c => char.IsLetterOrDigit(c) || c is '-' or '_')
                .ToArray());
            if (safeProduct.Length == 0) safeProduct = "producto";

            var path = Path.Combine(targetDirectory, $"{safeProduct}.json");
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, HealthCodec.Create(report));
            File.Move(temporary, path, overwrite: true);
            return new HealthPublishResult(true, path, string.Empty);
        }
        catch (Exception exception)
        {
            return new HealthPublishResult(false, string.Empty, exception.Message);
        }
    }
}
