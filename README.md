# SistemaMaestro Core

Núcleo delgado y compartido del catálogo **SistemaMaestro**.

Primera rebanada: **licencias offline** firmadas, con prueba de 30 días y avisos
que nunca bloquean la operación.

- .NET 10, sin dependencias externas.
- No conoce SQLite, ASP.NET, MAUI ni la UI de ningún producto.
- Compatible con el formato actual de POSale (nombres en español).
- Llave privada fuera del repositorio; el producto lleva solo la pública.

## Estado

**Versión 0.1.0.** 13 pruebas.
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
