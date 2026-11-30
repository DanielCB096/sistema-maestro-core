# SistemaMaestro Core

Núcleo delgado y compartido del catálogo **SistemaMaestro**.

Rebanadas actuales:
1. **Licencias offline** firmadas, con prueba de 30 días y avisos que nunca bloquean.
2. **Manifiesto de versión** firmado, con hash del paquete y decisión de actualización.
3. **Reporte de salud**, reglas de semáforo y publicación en la carpeta común del panel del dueño.

- .NET 10, sin dependencias externas.
- No conoce SQLite, ASP.NET, MAUI ni la UI de ningún producto.
- Compatible con el formato actual de POSale (nombres en español).
- Llave privada fuera del repositorio; el producto lleva solo la pública.

## Estado

**Versión 0.4.0.** 41 pruebas, `net8.0` (compatible con .NET 8 y .NET 10).
**Repo:** <https://github.com/DanielCB096/sistema-maestro-core>.

## Construir y probar

```powershell
dotnet test SistemaMaestro.Core.slnx -c Release
```

En esta PC, si `dotnet` no está en el PATH:

```powershell
& "$env:LOCALAPPDATA\dotnet10\dotnet.exe" test SistemaMaestro.Core.slnx -c Release
```

## CLI

```powershell
# Llaves (la privada queda en el perfil del usuario)
dotnet run --project src/SistemaMaestro.Cli -- keygen `
  --private "$env:USERPROFILE\.sistema-maestro\private.pem" `
  --public .\public.pem

# Emitir
dotnet run --project src/SistemaMaestro.Cli -- issue `
  --product taller --customer "Taller La Esquina" --license-id T-001 `
  --seats 1 --support-until 2027-11-30 --features "taller,whatsapp" `
  --private "$env:USERPROFILE\.sistema-maestro\private.pem" `
  --out .\licencia.sml

# Verificar
dotnet run --project src/SistemaMaestro.Cli -- verify `
  --public .\public.pem --file .\licencia.sml --product taller
```

## Uso desde un producto

```csharp
using SistemaMaestro.Core.Licensing;

var verificacion = LicenseCodec.Verify(contenido, PublicKeyPem, "taller");
var estado = LicenseEvaluator.Evaluate(
    verificacion.License,
    verificacion.IsValid,
    firstRun: primerArranque,
    now: DateOnly.FromDateTime(DateTime.Today));

// estado.Level: Licensed, Trial, TrialExpired, Invalid, SupportExpired
// estado.ShowWarning: el producto decide cómo mostrarlo; nunca bloquea.
```

El producto guarda su propio `primerArranque` (por ejemplo, un JSON junto a la
base). El núcleo no escribe archivos.

## Manifiesto de versión

```powershell
dotnet run --project src/SistemaMaestro.Cli -- manifest create `
  --product taller --app-version 0.4.0 --schema-version 3 `
  --file .\paquete.zip --url "https://.../paquete.zip" `
  --private "$env:USERPROFILE\.sistema-maestro\private.pem" `
  --out .\manifiesto.smlm

dotnet run --project src/SistemaMaestro.Cli -- manifest verify `
  --public .\public.pem --file .\manifiesto.smlm --product taller
```

El manifiesto incluye producto, versión, esquema, fecha, URL, SHA-256, canal y
notas. `ManifestEvaluator` decide si hay actualización, si requiere respaldo por
cambio de esquema y si se debe rechazar un esquema menor.

## Reporte de salud

El producto escribe `health.json` junto a sus datos. El núcleo solo lo lee y lo
valida; no abre la base ni llama a la red.

```json
{
  "version": 1,
  "product": "taller",
  "appVersion": "0.4.0",
  "schemaVersion": 3,
  "generatedAt": "2026-11-30T10:00:00-06:00",
  "license": { "hasLicense": true, "level": "Licensed", "customer": "Taller", "licenseId": "T-001", "supportUntil": "2027-11-30", "showWarning": false },
  "lastBackup": { "path": "backups/taller.db", "bytes": 4096, "sha256": "…", "verified": true, "createdAt": "2026-11-30T09:55:00-06:00" },
  "warnings": []
}
```

```powershell
dotnet run --project src/SistemaMaestro.Cli -- health show --file health.json
dotnet run --project src/SistemaMaestro.Cli -- health backup --file respaldo.db
```

## Panel del dueño

`HealthPanelRules` convierte un `health.json` en verde/ámbar/rojo/gris con reglas
puras y `HealthPublisher` copia el reporte a
`%ProgramData%\SistemaMaestro\health\{producto}.json`.

```csharp
var evaluation = HealthPanelRules.Evaluate(report, DateTimeOffset.Now);
var publish = HealthPublisher.Publish(report); // no lanza si no hay permiso
```

## Formato

```json
{
  "payload": "<json en base64>",
  "signature": "<RSA-PSS/SHA-256 en base64>"
}
```

Payload canónico:

```json
{
  "version": 1,
  "product": "taller",
  "customer": "Taller La Esquina",
  "licenseId": "T-001",
  "issued": "2026-11-30",
  "type": "perpetual",
  "seats": 1,
  "supportUntil": "2027-11-30",
  "features": ["taller", "whatsapp"],
  "notes": "Piloto"
}
```

También se leen los nombres de POSale: `producto`, `cliente`, `licenciaId`,
`emitida`, `tipo`, `cajas`, `soporteHasta`, `caracteristicas`, `notas`.

## Seguridad

- RSA 3072, PSS, SHA-256.
- La llave privada **nunca** entra al repositorio ni al instalador.
- La licencia no se ata al hardware; se puede mover con la carpeta de datos.
- Copiar una licencia a otro negocio es posible: el control real es soporte y la
  relación comercial, igual que en POSale.
- Si la firma es inválida, el producto muestra un aviso y sigue funcionando.

## Documentación

- [Núcleo delgado](https://github.com/DanielCB096/SistemaMaestro/blob/main/docs/02-arquitectura/nucleo-delgado.md)
- [ADR-021](https://github.com/DanielCB096/SistemaMaestro/blob/main/docs/07-decisiones/ADR-021-nucleo-licencias.md)

## Siguiente rebanada

Manifiesto de versión firmado: producto, versión, esquema mínimo, hash del
paquete y notas. No se implementa hasta integrar licencias en Taller y POSale.
