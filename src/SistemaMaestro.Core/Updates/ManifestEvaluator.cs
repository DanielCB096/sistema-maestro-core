namespace SistemaMaestro.Core.Updates;

/// <summary>
/// Compara un manifiesto con la versión instalada. No descarga ni aplica nada:
/// el producto decide cuándo actualizar y siempre respalda antes si hay esquema.
/// </summary>
public static class ManifestEvaluator
{
    public static UpdateDecision Evaluate(
        VersionManifest manifest,
        string currentAppVersion,
        int currentSchemaVersion)
    {
        if (!Version.TryParse(manifest.AppVersion, out var target))
        {
            return new UpdateDecision(false, false, false, "La versión del manifiesto no es válida.");
        }

        if (!Version.TryParse(currentAppVersion, out var current))
        {
            return new UpdateDecision(true, false, false, "La versión instalada no es válida.");
        }

        var schemaUpgrade = manifest.SchemaVersion > currentSchemaVersion;
        var schemaDowngrade = manifest.SchemaVersion < currentSchemaVersion;
        var versionUpgrade = target > current;
        var updateAvailable = versionUpgrade || schemaUpgrade;

        if (schemaDowngrade)
        {
            return new UpdateDecision(
                updateAvailable,
                false,
                false,
                $"El manifiesto usa esquema {manifest.SchemaVersion}, menor al instalado {currentSchemaVersion}. No se aplica.");
        }

        if (!updateAvailable)
        {
            return new UpdateDecision(
                false,
                true,
                false,
                $"La versión instalada {currentAppVersion} ya está al día.");
        }

        return new UpdateDecision(
            true,
            true,
            schemaUpgrade,
            schemaUpgrade
                ? $"Actualización {manifest.AppVersion} con cambio de esquema {currentSchemaVersion} → {manifest.SchemaVersion}. Respalda antes de aplicar."
                : $"Actualización {manifest.AppVersion} disponible. Sin cambio de esquema.");
    }
}
