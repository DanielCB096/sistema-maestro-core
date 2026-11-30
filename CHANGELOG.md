# Changelog

## 0.4.0 — 2026-11-30

- `HealthPanelRules` con semáforo verde/ámbar/rojo/gris, antigüedad y acciones.
- `HealthPublisher` publica en `%ProgramData%\SistemaMaestro\health\` sin romper si no hay permiso.
- `LicenseSummary.TrialDaysRemaining` para el panel.
- 41 pruebas.


## 0.3.0 — 2026-11-30

- Reporte de salud (`health.json`) con versión, esquema, licencia, último respaldo y avisos.
- `HealthCodec` lee/valida y calcula SHA-256/tamaño de un respaldo sin abrir la base.
- CLI `health show`, `health verify`, `health backup`.
- 29 pruebas.


## 0.2.3 — 2026-11-30

- Las fechas ISO con hora/zona (`2026-11-27T00:00:00-06:00`) se leen como fecha, sin perder el soporte de licencias POSale antiguas.
- 23 pruebas.


## 0.2.2 — 2026-11-30

- El sobre de licencia emite y acepta `firma` además de `signature`, para compatibilidad con licencias e instalaciones POSale existentes.
- 22 pruebas.


## 0.2.1 — 2026-11-30

- El paquete apunta solo a `net8.0` para que POSale (.NET 8) y los productos .NET 10 lo consuman sin multi-target.
- Sin cambios de API.


## 0.2.0 — 2026-11-30

- Manifiesto de versión firmado con producto, versión, esquema, URL, SHA-256, canal y notas.
- Evaluador de actualización: disponible, requiere respaldo por esquema y rechazo de downgrade.
- CLI `manifest create` / `manifest verify` con hash calculado desde el paquete.
- Multi-target `net8.0;net10.0` para POSale y los productos .NET 10.
- 22 pruebas.

## 0.1.0 — 2026-11-30

- Licencias offline RSA-PSS/SHA-256, compatibilidad POSale, prueba de 30 días y avisos.
- CLI `keygen`, `issue`, `verify`.
- 13 pruebas.
