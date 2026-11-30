# AGENTS — SistemaMaestro Core

Núcleo compartido del catálogo SistemaMaestro. No es un producto ni una
plataforma universal.

## Reglas

1. **Solo se extrae lo que ya está duplicado o es estable.** Si una pieza solo
   la usa un producto, no entra.
2. **Sin dependencias de producto:** nada de SQLite, ASP.NET, MAUI, UI ni rutas
   de instalación.
3. **La licencia nunca bloquea.** El núcleo devuelve un estado; el producto
   decide cómo mostrarlo.
4. **La llave privada no entra al repositorio.** Solo la pública se compila o se
   configura en el producto.
5. **Compatibilidad:** no romper el formato de POSale sin un adaptador y una
   prueba.
6. **Una rebanada, una prueba.** Cada capacidad nueva llega con pruebas y con una
   decisión en SistemaMaestro.
7. **Sin secretos, datos de clientes ni licencias reales** en pruebas.

## Comandos

```powershell
dotnet test SistemaMaestro.Core.slnx -c Release
dotnet run --project src/SistemaMaestro.Cli -- --help
```

## Estructura

- `src/SistemaMaestro.Core/Licensing`: payload, codec, evaluador.
- `src/SistemaMaestro.Cli`: herramienta de llaves, emisión y verificación.
- `tests/SistemaMaestro.Core.Tests`: 41 pruebas.

## Estado

- Licencias 0.1.0, manifiesto 0.2.0, salud 0.3.0 y panel 0.4.0 implementados y probados.
- Licencias integradas en Taller 0.3.0; manifiesto aún sin integrar.
- Pendiente: adaptador POSale, integración del manifiesto y publicación del paquete.
- No implementar manifiesto de versión, respaldos ni panel del dueño sin una
  decisión nueva.
