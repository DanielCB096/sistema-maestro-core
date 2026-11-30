using SistemaMaestro.Core.Licensing;

namespace SistemaMaestro.Core.Health;

/// <summary>
/// Resumen local de salud de una instalación. El producto lo escribe junto a sus
/// datos y el soporte/panel del dueño lo lee sin abrir la base ni la nube.
/// </summary>
public sealed class HealthReport
{
    public int Version { get; set; } = 1;
    public string Product { get; set; } = string.Empty;
    public string AppVersion { get; set; } = string.Empty;
    public int SchemaVersion { get; set; }
    public DateTimeOffset GeneratedAt { get; set; } = DateTimeOffset.Now;
    public string InstallId { get; set; } = string.Empty;
    public LicenseSummary? License { get; set; }
    public BackupSummary? LastBackup { get; set; }
    public List<string> Warnings { get; set; } = [];
    public string Notes { get; set; } = string.Empty;
}

public sealed class LicenseSummary
{
    public bool HasLicense { get; set; }
    public string Level { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public string LicenseId { get; set; } = string.Empty;
    public DateOnly? SupportUntil { get; set; }
    public int TrialDaysRemaining { get; set; }
    public bool ShowWarning { get; set; }

    public static LicenseSummary FromStatus(LicenseStatus status) => new()
    {
        HasLicense = status.HasLicense,
        Level = status.Level.ToString(),
        Customer = status.Customer,
        LicenseId = status.LicenseId,
        SupportUntil = status.SupportUntil,
        TrialDaysRemaining = status.TrialDaysRemaining,
        ShowWarning = status.ShowWarning,
    };
}

public sealed class BackupSummary
{
    public string Path { get; set; } = string.Empty;
    public long Bytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public bool Verified { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed record HealthVerification(
    bool IsValid,
    HealthReport? Report,
    string Error);
