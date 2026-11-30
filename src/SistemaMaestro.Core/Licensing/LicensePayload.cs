using System.Text.Json.Serialization;

namespace SistemaMaestro.Core.Licensing;

/// <summary>
/// Contenido firmado de una licencia. No se ata al hardware: el archivo se
/// puede mover a otra instalación y la verificación es solo de firma y datos.
/// </summary>
public sealed class LicensePayload
{
    public int Version { get; set; } = 1;
    public string Product { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public string LicenseId { get; set; } = string.Empty;
    public DateOnly Issued { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Type { get; set; } = "perpetual";
    public int Seats { get; set; } = 1;
    public DateOnly? SupportUntil { get; set; }
    public List<string> Features { get; set; } = [];
    public string Notes { get; set; } = string.Empty;
}

/// <summary>Archivo portable: payload en base64 y firma RSA-PSS.</summary>
public sealed class LicenseEnvelope
{
    public string Payload { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;

    // POSale usó "firma" durante su primera versión. Se emite y acepta para no
    // invalidar licencias ni instalaciones anteriores.
    [JsonPropertyName("firma")]
    public string? Firma { get; set; }
}

public sealed record LicenseVerification(
    bool IsValid,
    LicensePayload? License,
    string Error);

public enum LicenseLevel
{
    Licensed,
    Trial,
    TrialExpired,
    Invalid,
    SupportExpired,
}

/// <summary>Estado que el producto muestra al dueño. Nunca bloquea por sí solo.</summary>
public sealed record LicenseStatus(
    LicenseLevel Level,
    string Title,
    string Detail,
    bool HasLicense,
    bool SupportExpired,
    string Customer,
    string LicenseId,
    DateOnly? SupportUntil,
    int TrialDaysRemaining,
    bool ShowWarning);
