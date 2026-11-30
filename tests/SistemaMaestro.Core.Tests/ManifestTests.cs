using System.Text.Json;
using SistemaMaestro.Core.Updates;

namespace SistemaMaestro.Core.Tests;

public sealed class ManifestTests : IClassFixture<KeysFixture>
{
    private readonly KeysFixture _keys;
    private const string Sha = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    public ManifestTests(KeysFixture keys) => _keys = keys;

    private VersionManifest Manifiesto(string product = "taller", string version = "0.4.0", int schema = 3) => new()
    {
        Product = product,
        AppVersion = version,
        SchemaVersion = schema,
        ReleasedAt = new DateOnly(2026, 11, 30),
        PackageUrl = "https://example.com/taller-0.4.0.zip",
        Sha256 = Sha,
        Channel = "stable",
        Notes = "Mejoras de licencia",
    };

    [Fact]
    public void Roundtrip_FirmaYLeeElManifiesto()
    {
        var content = ManifestCodec.Create(Manifiesto(), _keys.PrivatePem);
        var result = ManifestCodec.Verify(content, _keys.PublicPem, "taller");

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("0.4.0", result.Manifest!.AppVersion);
        Assert.Equal(3, result.Manifest.SchemaVersion);
        Assert.Equal(Sha, result.Manifest.Sha256);
        Assert.Equal("stable", result.Manifest.Channel);
    }

    [Fact]
    public void ManifiestoAlterado_NoVerifica()
    {
        var content = ManifestCodec.Create(Manifiesto(), _keys.PrivatePem);
        using var document = JsonDocument.Parse(content);
        var payload = Convert.FromBase64String(document.RootElement.GetProperty("payload").GetString()!);
        payload[10] ^= 0xFF;
        var alterado = JsonSerializer.Serialize(new
        {
            payload = Convert.ToBase64String(payload),
            signature = document.RootElement.GetProperty("signature").GetString(),
        });

        var result = ManifestCodec.Verify(alterado, _keys.PublicPem, "taller");

        Assert.False(result.IsValid);
        Assert.Contains("firma", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProductoEquivocado_NoVerifica()
    {
        var content = ManifestCodec.Create(Manifiesto("taller"), _keys.PrivatePem);

        var result = ManifestCodec.Verify(content, _keys.PublicPem, "posale");

        Assert.False(result.IsValid);
        Assert.Contains("posale", result.Error);
    }

    [Fact]
    public void ShaInvalido_NoSeFirma()
    {
        var manifest = Manifiesto();
        manifest.Sha256 = "abc";

        Assert.Throws<ArgumentException>(() => ManifestCodec.Create(manifest, _keys.PrivatePem));
    }

    [Fact]
    public void VersionInvalida_NoSeFirma()
    {
        var manifest = Manifiesto();
        manifest.AppVersion = "cuatro";

        Assert.Throws<ArgumentException>(() => ManifestCodec.Create(manifest, _keys.PrivatePem));
    }

    [Fact]
    public void Evaluador_DetectaActualizacionConRespaldo()
    {
        var decision = ManifestEvaluator.Evaluate(Manifiesto(), "0.3.0", 2);

        Assert.True(decision.UpdateAvailable);
        Assert.True(decision.CanApply);
        Assert.True(decision.RequiresBackup);
        Assert.Contains("Respalda", decision.Detail);
    }

    [Fact]
    public void Evaluador_VersionAlDia_NoActualiza()
    {
        var decision = ManifestEvaluator.Evaluate(Manifiesto(), "0.4.0", 3);

        Assert.False(decision.UpdateAvailable);
        Assert.True(decision.CanApply);
        Assert.False(decision.RequiresBackup);
    }

    [Fact]
    public void Evaluador_EsquemaMenor_NoSeAplica()
    {
        var decision = ManifestEvaluator.Evaluate(Manifiesto(schema: 1), "0.3.0", 2);

        Assert.False(decision.CanApply);
        Assert.Contains("esquema", decision.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ComputeSha256_CalculaElHashDelArchivo()
    {
        var path = Path.Combine(Path.GetTempPath(), "sml-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, "abc");
        try
        {
            Assert.Equal(Sha, ManifestCodec.ComputeSha256(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
