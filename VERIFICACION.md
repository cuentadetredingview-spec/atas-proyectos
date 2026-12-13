# Verificación local — 2026-12-13

Revisión del repositorio hecha en la máquina del usuario (Windows, Git Bash, ATAS X
instalado en `C:\Program Files\ATAS X`). Se revisaron las dos rondas: el estado inicial
y los commits nuevos `0add154` y `0a24d9c`.

## Entorno

| Dato | Valor |
|---|---|
| .NET SDK | 10.0.405, instalado por usuario en `C:\Users\elsa_\.dotnet` (no había SDK) |
| ATAS | `C:\Program Files\ATAS X`, DLLs presentes |
| Comandos | `export PATH="$HOME/.dotnet:$PATH"` antes de `dotnet` |
| Commit revisado | `0a24d9c` (Publish the built indicator and the install folder) |

## Resultado

| Proyecto | Comando | Resultado |
|---|---|---|
| SessionIntelligence | `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | compila, 0 errores, 0 advertencias |
| DeepTradesOrderFlow | `dotnet build DeepTradesOrderFlow.csproj -c Release` | compila tras el arreglo de abajo, 0 errores, 0 advertencias |
| Pruebas de lógica | `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests` | `passed: 131, failed: 0` |

## DLL publicado

`SessionIntelligence/dist/SessionIntelligence.dll` mide 54 272 bytes y su SHA-256 es
`1514e3b071bbddc393556b6ea40d6caa01366a4f3422b02e0325ef96eba89b76`. Coincide con lo que
dicen `dist/LEEME.txt` y `SessionIntelligence/README.md`.

Una compilación nueva de este mismo código da el mismo tamaño y otro hash
(`7f21a368c9e5ec194782990e6cbb5d33c2c79348a22464835938d8f0edcb8dfd`). La compilación no
es reproducible byte a byte. El hash del `README` sirve para comprobar que la descarga
llegó entera; no sirve para probar de qué código salió el archivo.

## Defecto encontrado y corregido

**Síntoma.** `DeepTradesOrderFlow.csproj` fallaba con 9 × `CS0579: atributo duplicado`
(`AssemblyCompanyAttribute`, `AssemblyVersionAttribute`, …).

**Causa.** El `.csproj` de la raíz usa los globs por defecto de MSBuild, así que compilaba
también `SessionIntelligence/**`, incluidos sus archivos generados
`obj/Release/net10.0-windows/SessionIntelligence.AssemblyInfo.cs`. Dos `AssemblyInfo`
en la misma compilación dan ese error.

**Arreglo.** En `DeepTradesOrderFlow.csproj`:

```xml
<ItemGroup>
  <Compile Remove="SessionIntelligence\**" />
  <None Remove="SessionIntelligence\**" />
  <Compile Remove="out\**;bin\**;obj\**" />
</ItemGroup>
```

Regla para el futuro: cada indicador en su carpeta, y el `.csproj` que vive en una carpeta
con otro proyecto dentro debe excluirlo explícitamente.

## Observaciones (no corregidas)

1. **`SessionIntelligenceIndicator.OnCalculate`** — cuando `GetCandle` lanza, se pone
   `_engine = null`, y como la condición de reconstrucción es `bar == 0 || _engine is null`,
   el motor se crea **a mitad del histórico** sin volver a pasar las barras anteriores. Los
   rangos quedarían vacíos hasta la siguiente recarga. El commit `0add154` añadió la guarda
   de `bar` y el `try` alrededor de `GetCandle`, pero no el relleno desde la barra 0. Es un
   caso raro; el arreglo es reconstruir desde 0 cuando `_engine is null` y `bar > 0`.
2. **`DeepTradesOrderFlow`** — `_pens` cachea un lápiz por color; al mover `Opacity`
   el color cambia y el diccionario crece sin límite (máximo 101 entradas, no es grave).
   Además `GetPercentileThreshold` ordena hasta `LookbackBars` valores en cada barra
   (`O(n · k log k)`): aceptable con 100 velas, a medir con históricos largos.
3. **Sin ver en pantalla.** Ni el dibujo de Deep Trades ni el de Session Intelligence se
   han mirado en ATAS. Compilan y la lógica pasa las pruebas; el aspecto visual sigue
   siendo el punto pendiente del `05-plan-de-pruebas.md`.

## Siguiente paso del plan del repo

V2: POC/VAH/VAL del RTH y del día anterior (R-09), targets manuales, Half GAP como evento
(G-05) y aviso de cobro. La infraestructura de perfil ya existe
(`ProfileClassifier`, `DayState.Profile`); falta acumular el perfil del RTH, exponerlo en
`SessionSnapshot`, dibujarlo en `ChartProjection` y añadir su fila al dashboard.
