using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SistemaMaestro.Core.Licensing;

namespace SistemaMaestro.Core.Tests;

public sealed class KeysFixture : IDisposable
{
    private readonly RSA _rsa;

    public KeysFixture()
    {
        _rsa = RSA.Create(3072);
        PrivatePem = _rsa.ExportRSAPrivateKeyPem();
        PublicPem = _rsa.ExportSubjectPublicKeyInfoPem();
    }

    public string PrivatePem { get; }
    public string PublicPem { get; }

    public void Dispose() => _rsa.Dispose();
}

public sealed class LicenseTests : IClassFixture<KeysFixture>
{
    private readonly KeysFixture _keys;
    private static readonly DateOnly Hoy = new(2026, 11, 30);

    public LicenseTests(KeysFixture keys) => _keys = keys;

    private LicensePayload Licencia(string product = "taller") => new()
    {
        Product = product,
        Customer = "Taller La Esquina",
        LicenseId = "T-001",
        Issued = new DateOnly(2026, 11, 30),
        Seats = 1,
        SupportUntil = new DateOnly(2027, 11, 30),
        Features = ["taller", "whatsapp"],
        Notes = "Piloto",
    };

    [Fact]
    public void Roundtrip_FirmaYLeeLaLicencia()
    {
        var content = LicenseCodec.Create(Licencia(), _keys.PrivatePem);
        var result = LicenseCodec.Verify(content, _keys.PublicPem, "taller");

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("Taller La Esquina", result.License!.Customer);
        Assert.Equal(1, result.License.Seats);
        Assert.Equal(new DateOnly(2027, 11, 30), result.License.SupportUntil);
        Assert.Equal(["taller", "whatsapp"], result.License.Features);
    }

    [Fact]
    public void LicenciaAlterada_NoVerifica()
    {
        var content = LicenseCodec.Create(Licencia(), _keys.PrivatePem);
        using var document = JsonDocument.Parse(content);
        var payload = Convert.FromBase64String(document.RootElement.GetProperty("payload").GetString()!);
        payload[10] ^= 0xFF;
        var signature = document.RootElement.GetProperty("signature").GetString();
        var alterado = JsonSerializer.Serialize(new
        {
            payload = Convert.ToBase64String(payload),
            signature,
        });

        var result = LicenseCodec.Verify(alterado, _keys.PublicPem, "taller");

        Assert.False(result.IsValid);
        Assert.Contains("firma", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProductoEquivocado_NoVerifica()
    {
        var content = LicenseCodec.Create(Licencia("taller"), _keys.PrivatePem);

        var result = LicenseCodec.Verify(content, _keys.PublicPem, "posale");

        Assert.False(result.IsValid);
        Assert.Contains("posale", result.Error);
    }

    [Fact]
    public void FormatoPosale_SeLeeConNombresEnEspanol()
    {
        const string legacy = """
            {
              "version": 1,
              "producto": "POSale",
              "cliente": "Abarrotes La Esquina",
              "licenciaId": "POS-001",
              "emitida": "2026-11-27",
              "tipo": "Perpetua",
              "cajas": 2,
              "soporteHasta": "2027-11-27",
              "notas": "Cliente piloto"
            }
            """;

        var content = LicenseCodec.CreateFromJson(legacy, _keys.PrivatePem);
        var result = LicenseCodec.Verify(content, _keys.PublicPem, "posale");

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("Abarrotes La Esquina", result.License!.Customer);
        Assert.Equal(2, result.License.Seats);
        Assert.Equal(new DateOnly(2027, 11, 27), result.License.SupportUntil);
    }

    [Fact]
    public void LicenciaSinCliente_NoSeCrea()
    {
        var license = Licencia();
        license.Customer = " ";

        Assert.Throws<ArgumentException>(() => LicenseCodec.Create(license, _keys.PrivatePem));
    }

    [Fact]
    public void JsonSinProducto_NoSeFirma()
    {
        Assert.Throws<ArgumentException>(() =>
            LicenseCodec.CreateFromJson("""{"cliente":"X","licenciaId":"1"}""", _keys.PrivatePem));
    }

    [Fact]
    public void Prueba_CalculaDiasRestantes()
    {
        var inicio = Hoy.AddDays(-10);

        var status = LicenseEvaluator.Evaluate(null, false, inicio, Hoy);

        Assert.Equal(LicenseLevel.Trial, status.Level);
        Assert.Equal(20, status.TrialDaysRemaining);
        Assert.False(status.ShowWarning); // el aviso aparece al llegar a 7 días
    }

    [Fact]
    public void PruebaVencida_NoBloquea()
    {
        var status = LicenseEvaluator.Evaluate(null, false, Hoy.AddDays(-30), Hoy);

        Assert.Equal(LicenseLevel.TrialExpired, status.Level);
        Assert.True(status.ShowWarning);
        Assert.Equal(0, status.TrialDaysRemaining);
    }

    [Fact]
    public void LicenciaValida_NoMuestraAviso()
    {
        var status = LicenseEvaluator.Evaluate(
            Licencia(), true, null, Hoy, supportWarningDays: 30);

        Assert.Equal(LicenseLevel.Licensed, status.Level);
        Assert.False(status.ShowWarning);
        Assert.True(status.HasLicense);
    }

    [Fact]
    public void SoportePorVencer_MuestraAvisoSinBloquear()
    {
        var license = Licencia();
        license.SupportUntil = Hoy.AddDays(10);

        var status = LicenseEvaluator.Evaluate(license, true, null, Hoy);

        Assert.Equal(LicenseLevel.Licensed, status.Level);
        Assert.True(status.ShowWarning);
        Assert.Contains("vence", status.Detail);
    }

    [Fact]
    public void SoporteVencido_EsAvisoNoBloqueo()
    {
        var license = Licencia();
        license.SupportUntil = Hoy.AddDays(-1);

        var status = LicenseEvaluator.Evaluate(license, true, null, Hoy);

        Assert.Equal(LicenseLevel.SupportExpired, status.Level);
        Assert.True(status.ShowWarning);
        Assert.True(status.SupportExpired);
    }

    [Fact]
    public void FirmaInvalida_ReportaInvalida()
    {
        var status = LicenseEvaluator.Evaluate(Licencia(), false, null, Hoy);

        Assert.Equal(LicenseLevel.Invalid, status.Level);
        Assert.True(status.ShowWarning);
        Assert.False(status.HasLicense);
    }

    [Fact]
    public void PruebaSinFecha_IniciaHoy()
    {
        var status = LicenseEvaluator.Evaluate(null, false, null, Hoy);

        Assert.Equal(LicenseLevel.Trial, status.Level);
        Assert.Equal(30, status.TrialDaysRemaining);
    }

    [Fact]
    public void FormatoPosale_AceptaFechaConHoraYOffset()
    {
        const string legacy = """
            {
              "version": 1,
              "producto": "POSale",
              "cliente": "Abarrotes",
              "licenciaId": "POS-009",
              "emitida": "2026-11-27T00:00:00-06:00",
              "tipo": "Perpetua",
              "cajas": 1,
              "soporteHasta": "2027-11-27T00:00:00-06:00",
              "notas": ""
            }
            """;

        var content = LicenseCodec.CreateFromJson(legacy, _keys.PrivatePem);
        var result = LicenseCodec.Verify(content, _keys.PublicPem, "posale");

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(new DateOnly(2027, 11, 27), result.License!.SupportUntil);
        Assert.Equal(new DateOnly(2026, 11, 27), result.License.Issued);
    }

}