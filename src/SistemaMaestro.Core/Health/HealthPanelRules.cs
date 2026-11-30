namespace SistemaMaestro.Core.Health;

public enum HealthPanelLevel
{
    Gray,
    Green,
    Amber,
    Red,
}

public sealed record HealthPanelThresholds(
    int StaleAfterHours = 24,
    int BackupAmberDays = 3,
    int BackupRedDays = 7)
{
    public static HealthPanelThresholds Default { get; } = new();
}

public sealed record HealthPanelEvaluation(
    HealthPanelLevel Level,
    string Title,
    string Detail,
    IReadOnlyList<string> Actions,
    int? BackupAgeDays,
    bool IsStale);

/// <summary>
/// Convierte un health.json en el semáforo del panel del dueño. Es pura y no
/// conoce archivos ni productos: recibe el reporte y la hora actual.
/// </summary>
public static class HealthPanelRules
{
    public static HealthPanelEvaluation Evaluate(
        HealthReport? report,
        DateTimeOffset now,
        HealthPanelThresholds? thresholds = null)
    {
        thresholds ??= HealthPanelThresholds.Default;

        if (report is null)
        {
            return new HealthPanelEvaluation(
                HealthPanelLevel.Gray,
                "Sin información",
                "El producto no está instalado o no publicó su estado.",
                [],
                null,
                false);
        }

        var stale = report.GeneratedAt == default ||
                    now - report.GeneratedAt > TimeSpan.FromHours(thresholds.StaleAfterHours);
        if (stale)
        {
            return new HealthPanelEvaluation(
                HealthPanelLevel.Gray,
                "Información desactualizada",
                $"El último estado de {report.Product} tiene más de {thresholds.StaleAfterHours} horas.",
                [$"Abre {report.Product} para que vuelva a publicar su estado."],
                BackupAge(report, now),
                true);
        }

        var red = new List<string>();
        var amber = new List<string>();
        var actions = new List<string>();

        var level = (report.License?.Level ?? string.Empty).ToLowerInvariant();
        if (level is "invalid" or "invalida")
        {
            red.Add("La licencia no es válida.");
            actions.Add($"Abre {report.Product} y revisa la licencia.");
        }
        else if (level is "trialexpired")
        {
            red.Add("La prueba terminó.");
            actions.Add($"Abre {report.Product} e importa una licencia.");
        }
        else if (level is "supportexpired")
        {
            amber.Add("El soporte venció; la licencia sigue activa.");
        }
        else if (level is "trial" && report.License?.ShowWarning == true)
        {
            amber.Add($"La prueba está por terminar ({report.License.TrialDaysRemaining} días).");
        }

        var backupAge = BackupAge(report, now);
        if (report.LastBackup is null)
        {
            red.Add("No hay un respaldo registrado.");
            actions.Add($"Abre {report.Product} y crea un respaldo.");
        }
        else if (!report.LastBackup.Verified)
        {
            red.Add("El último respaldo no está verificado.");
            actions.Add($"Abre {report.Product} y verifica el respaldo.");
        }
        else if (backupAge >= thresholds.BackupRedDays)
        {
            red.Add($"El último respaldo verificado tiene {backupAge} días.");
            actions.Add($"Abre {report.Product} y crea un respaldo nuevo.");
        }
        else if (backupAge >= thresholds.BackupAmberDays)
        {
            amber.Add($"El último respaldo verificado tiene {backupAge} días.");
            actions.Add($"Abre {report.Product} y crea un respaldo nuevo.");
        }

        if (report.Warnings.Count > 0 && red.Count == 0)
        {
            amber.AddRange(report.Warnings);
        }

        if (red.Count > 0)
        {
            return new HealthPanelEvaluation(
                HealthPanelLevel.Red,
                "Requiere atención",
                red[0],
                actions.Distinct().ToList(),
                backupAge,
                false);
        }

        if (amber.Count > 0)
        {
            return new HealthPanelEvaluation(
                HealthPanelLevel.Amber,
                "Revisa esto",
                amber[0],
                actions.Distinct().ToList(),
                backupAge,
                false);
        }

        return new HealthPanelEvaluation(
            HealthPanelLevel.Green,
            "Todo en orden",
            "Licencia y respaldo al día.",
            [],
            backupAge,
            false);
    }

    private static int? BackupAge(HealthReport report, DateTimeOffset now)
    {
        if (report.LastBackup is not { } backup || backup.CreatedAt == default) return null;
        var days = (int)Math.Floor((now - backup.CreatedAt).TotalDays);
        return Math.Max(0, days);
    }
}
