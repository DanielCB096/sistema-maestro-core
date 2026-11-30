using SistemaMaestro.Core.Health;
using SistemaMaestro.Core.Licensing;

namespace SistemaMaestro.Core.Tests;

public sealed class HealthTests
{
    private const string Sha = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    private static HealthReport Reporte() => new()
    {
        Product = "taller",
        AppVersion = "0.4.0",
        SchemaVersion = 3,
        GeneratedAt = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.FromHours(-6)),
        License = new LicenseSummary
        {
            HasLicense = true,
            Level = "Licensed",
            Customer = "Taller La Esquina",
            LicenseId = "T-001",
            SupportUntil = new DateOnly(2027, 11, 30),
            ShowWarning = false,
        },
        LastBackup = new BackupSummary
        {
            Path = "/datos/backups/taller.db",
            Bytes = 4096,
            Sha256 = Sha,
            Verified = true,
            CreatedAt = new DateTimeOffset(2026, 11, 30, 9, 55, 0, TimeSpan.FromHours(-6)),
        },
        Warnings = ["Soporte por vencer"],
        Notes = "Prueba",
    };

    [Fact]
    public void Reporte_SeEscribeYLee()
    {
        var json = HealthCodec.Create(Reporte());
        var result = HealthCodec.Read(json);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal("taller", result.Report!.Product);
        Assert.Equal("0.4.0", result.Report.AppVersion);
        Assert.Equal("T-001", result.Report.License!.LicenseId);
        Assert.True(result.Report.LastBackup!.Verified);
        Assert.Equal(["Soporte por vencer"], result.Report.Warnings);
    }

    [Fact]
    public void ReporteSinProducto_NoSeCrea()
    {
        var report = Reporte();
        report.Product = " ";

        Assert.Throws<ArgumentException>(() => HealthCodec.Create(report));
    }

    [Fact]
    public void ReporteConJsonInvalido_NoSeLee()
    {
        var result = HealthCodec.Read("{roto");

        Assert.False(result.IsValid);
        Assert.Contains("JSON", result.Error);
    }

    [Fact]
    public void Backup_CalculaHashYBytes()
    {
        var path = Path.Combine(Path.GetTempPath(), "sml-health-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, "abc");
        try
        {
            var backup = HealthCodec.DescribeBackup(path, verified: true);

            Assert.Equal(3, backup.Bytes);
            Assert.Equal(Sha, backup.Sha256);
            Assert.True(backup.Verified);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BackupInexistente_Falla()
    {
        Assert.Throws<FileNotFoundException>(() =>
            HealthCodec.DescribeBackup(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), true));
    }

    [Fact]
    public void LicenseSummary_SeDerivaDelEstado()
    {
        var status = new LicenseStatus(
            LicenseLevel.Trial,
            "Prueba",
            "Quedan 10 días",
            false,
            false,
            string.Empty,
            string.Empty,
            null,
            10,
            true);

        var summary = LicenseSummary.FromStatus(status);

        Assert.False(summary.HasLicense);
        Assert.Equal("Trial", summary.Level);
        Assert.Equal(10, status.TrialDaysRemaining);
        Assert.True(summary.ShowWarning);
    }
}
