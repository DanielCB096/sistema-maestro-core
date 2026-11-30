namespace SistemaMaestro.Core.Licensing;

/// <summary>
/// Calcula el aviso que el producto muestra. No escribe archivos ni bloquea:
/// el producto decide cómo presentar el estado.
/// </summary>
public static class LicenseEvaluator
{
    public const int DefaultTrialDays = 30;
    public const int DefaultSupportWarningDays = 30;

    public static LicenseStatus Evaluate(
        LicensePayload? license,
        bool signatureValid,
        DateOnly? firstRun,
        DateOnly now,
        int trialDays = DefaultTrialDays,
        int supportWarningDays = DefaultSupportWarningDays)
    {
        if (license is not null && signatureValid)
        {
            var supportExpired = license.SupportUntil is { } until && until < now;
            if (supportExpired)
            {
                return new LicenseStatus(
                    LicenseLevel.SupportExpired,
                    "Soporte vencido",
                    $"La licencia de {license.Customer} es válida, pero el soporte venció el {license.SupportUntil:yyyy-MM-dd}.",
                    true,
                    true,
                    license.Customer,
                    license.LicenseId,
                    license.SupportUntil,
                    0,
                    true);
            }

            var warning = license.SupportUntil is { } supportUntil
                && supportUntil <= now.AddDays(supportWarningDays);
            var detail = warning
                ? $"La licencia de {license.Customer} es válida. El soporte vence el {license.SupportUntil:yyyy-MM-dd}."
                : $"Licencia válida de {license.Customer}.";

            return new LicenseStatus(
                LicenseLevel.Licensed,
                warning ? "Soporte por vencer" : "Licencia activa",
                detail,
                true,
                false,
                license.Customer,
                license.LicenseId,
                license.SupportUntil,
                0,
                warning);
        }

        if (license is not null && !signatureValid)
        {
            return new LicenseStatus(
                LicenseLevel.Invalid,
                "Licencia inválida",
                "El archivo de licencia no se pudo verificar. La aplicación sigue funcionando.",
                false,
                false,
                string.Empty,
                string.Empty,
                null,
                0,
                true);
        }

        var start = firstRun ?? now;
        if (start > now) start = now;
        var used = now.DayNumber - start.DayNumber;
        var remaining = Math.Max(0, trialDays - used);

        if (remaining > 0)
        {
            return new LicenseStatus(
                LicenseLevel.Trial,
                "Prueba",
                $"Te quedan {remaining} día{(remaining == 1 ? string.Empty : "s")} de prueba.",
                false,
                false,
                string.Empty,
                string.Empty,
                null,
                remaining,
                remaining <= 7);
        }

        return new LicenseStatus(
            LicenseLevel.TrialExpired,
            "Prueba terminada",
            "La prueba terminó. La aplicación sigue funcionando; activa una licencia para quitar el aviso.",
            false,
            false,
            string.Empty,
            string.Empty,
            null,
            0,
            true);
    }
}
