using SistemaMaestro.Core.Health;

namespace SistemaMaestro.Core.Tests;

public sealed class HealthPanelTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(-6));

    private static HealthReport Reporte(
        string licenseLevel = "Licensed",
        int trialDays = 0,
        bool showWarning = false,
        DateTimeOffset? backupAt = null,
        bool verified = true,
        int? noBackup = null,
        List<string>? warnings = null,
        DateTimeOffset? generatedAt = null) => new()
    {
        Product = "taller",
        AppVersion = "0.4.0",
        SchemaVersion = 2,
        GeneratedAt = generatedAt ?? Now,
        License = new LicenseSummary
        {
            HasLicense = licenseLevel == "Licensed",
            Level = licenseLevel,
            TrialDaysRemaining = trialDays,
            ShowWarning = showWarning,
        },
        LastBackup = noBackup == 1 ? null : new BackupSummary
        {
            Path = "backup.db",
            Bytes = 100,
            Sha256 = new string('a', 64),
            Verified = verified,
            CreatedAt = backupAt ?? Now.AddDays(-1),
        },
        Warnings = warnings ?? [],
    };

    [Fact]
    public void SinReporte_EsGris()
    {
        var result = HealthPanelRules.Evaluate(null, Now);

        Assert.Equal(HealthPanelLevel.Gray, result.Level);
    }

    [Fact]
    public void ReporteViejo_EsGris()
    {
        var result = HealthPanelRules.Evaluate(
            Reporte(generatedAt: Now.AddHours(-30)), Now);

        Assert.Equal(HealthPanelLevel.Gray, result.Level);
        Assert.True(result.IsStale);
    }

    [Fact]
    public void LicenciaInvalida_EsRojo()
    {
        var result = HealthPanelRules.Evaluate(Reporte("Invalid"), Now);

        Assert.Equal(HealthPanelLevel.Red, result.Level);
        Assert.Contains("licencia", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PruebaVencida_EsRojo()
    {
        var result = HealthPanelRules.Evaluate(Reporte("TrialExpired"), Now);

        Assert.Equal(HealthPanelLevel.Red, result.Level);
    }

    [Fact]
    public void SinRespaldo_EsRojo()
    {
        var report = Reporte(noBackup: 1);
        var result = HealthPanelRules.Evaluate(report, Now);

        Assert.Equal(HealthPanelLevel.Red, result.Level);
        Assert.Null(result.BackupAgeDays);
    }

    [Fact]
    public void RespaldoNoVerificado_EsRojo()
    {
        var result = HealthPanelRules.Evaluate(Reporte(verified: false), Now);

        Assert.Equal(HealthPanelLevel.Red, result.Level);
    }

    [Fact]
    public void RespaldoDeOchoDias_EsRojo()
    {
        var result = HealthPanelRules.Evaluate(Reporte(backupAt: Now.AddDays(-8)), Now);

        Assert.Equal(HealthPanelLevel.Red, result.Level);
        Assert.Equal(8, result.BackupAgeDays);
    }

    [Fact]
    public void RespaldoDeCuatroDias_EsAmbar()
    {
        var result = HealthPanelRules.Evaluate(Reporte(backupAt: Now.AddDays(-4)), Now);

        Assert.Equal(HealthPanelLevel.Amber, result.Level);
    }

    [Fact]
    public void SoporteVencido_EsAmbar()
    {
        var result = HealthPanelRules.Evaluate(Reporte("SupportExpired"), Now);

        Assert.Equal(HealthPanelLevel.Amber, result.Level);
    }

    [Fact]
    public void TodoEnOrden_EsVerde()
    {
        var result = HealthPanelRules.Evaluate(Reporte(), Now);

        Assert.Equal(HealthPanelLevel.Green, result.Level);
        Assert.Equal(1, result.BackupAgeDays);
    }

    [Fact]
    public void PublicaYLeeElReporteEnLaCarpetaComun()
    {
        var directory = Path.Combine(Path.GetTempPath(), "sml-panel-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = HealthPublisher.Publish(Reporte(), directory);

            Assert.True(result.Ok, result.Error);
            Assert.True(File.Exists(result.Path));
            Assert.Equal(Path.Combine(directory, "taller.json"), result.Path);
            Assert.True(HealthCodec.ReadFile(result.Path).IsValid);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SiNoPuedePublicar_NoLanza()
    {
        var path = Path.Combine(Path.GetTempPath(), "sml-file-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "x");
        try
        {
            var result = HealthPublisher.Publish(Reporte(), path);
            Assert.False(result.Ok);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
