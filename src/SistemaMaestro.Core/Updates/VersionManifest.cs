namespace SistemaMaestro.Core.Updates;

/// <summary>
/// Describe una versión publicada de un producto. El payload se firma igual que
/// una licencia; el producto descarga el paquete y compara hash/versión/esquema.
/// </summary>
public sealed class VersionManifest
{
    public int Version { get; set; } = 1;
    public string Product { get; set; } = string.Empty;
    public string AppVersion { get; set; } = string.Empty;
    public int SchemaVersion { get; set; }
    public DateOnly ReleasedAt { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string PackageUrl { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string Channel { get; set; } = "stable";
    public string Notes { get; set; } = string.Empty;
}

public sealed class ManifestEnvelope
{
    public string Payload { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;
}

public sealed record ManifestVerification(
    bool IsValid,
    VersionManifest? Manifest,
    string Error);

public sealed record UpdateDecision(
    bool UpdateAvailable,
    bool CanApply,
    bool RequiresBackup,
    string Detail);
