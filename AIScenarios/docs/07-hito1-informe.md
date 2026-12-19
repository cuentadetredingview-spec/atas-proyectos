# 07 — Informe del Hito 1 (Fase 2)

**Fecha:** 2026-12-19
**Rama:** `feat/ai-scenarios-fase2` (creada desde `main` con el PR #5 mergeado).
**Alcance:** solo Hito 1. No hay código del Hito 2 (lector de ATAS, Order Flow, calidad de datos, contrato de eventos).

## 1. Qué se hizo

- Proyecto independiente `AIScenarios/AIScenarios.csproj` que enlaza
  `../SessionIntelligence/src/Core/*.cs` como fuente de solo lectura
  (`Link="LinkedCore\..."`). No copia archivos ni incluye `src/Chart` ni
  `SessionIntelligenceIndicator.cs`.
- Exclusión de `AIScenarios\**` en `DeepTradesOrderFlow.csproj` (`Compile Remove` y
  `None Remove`) para que el proyecto raíz no recoja estos archivos.
- `AIScenariosIndicator` mínimo: lee barras con las mismas guardas que el original
  (`GetCandle`, índice, `try/catch`), reconstruye desde la barra 0 si hace falta y
  alimenta el `SessionEngine` enlazado. Sin panel ni dibujo.
- `AIScenariosSpec`: configuración propia sin tipos de ATAS. Producción con Área de
  Valor 68 % (`Build()`); perfil de paridad con 70 % (`Parity()`); el resto de
  parámetros iguales al original.
- Parámetro provisional `PreviousRthNarrowThresholdPoints = 150` (rango RTH previo
  ≤ 150 puntos para la excepción de P-19). Solo lo usa el diagnóstico de Hito 1 como
  bandera; no se aplica al Core enlazado.
- Arnés inicial `AIScenarios/tests/AIScenarios.Tests`: ejecutable de consola que
  compila el Core y `AIScenariosSpec` sin ATAS. Compara original contra AI SCENARIOS
  con el perfil de paridad (70 %) barra por barra: `SessionSnapshot`, `TargetEngine`
  (`BuildLevels` + `BuildExtensions`), `ProjectionEngine`, `ProbabilityEngine` y
  `DashboardBuilder`. También registra las diferencias del perfil 68 % contra el 70 %
  (informativo, no es fallo de paridad).
- Diagnósticos incluidos:
  1. **P-18 / P-19:** PH tocado, PL tocado, ambos y ninguno; con sesión RTH previa
     amplia (275 pts) y estrecha (144.75 pts, ejemplo del curso). Registra estado de
     P-18, aparición y estado de P-19, tamaño previo y si se activa la bandera
     provisional de sesión estrecha.
  2. **OTF y Fase de Mercado dentro del IB:** consolidación dentro del IB, OTF
     alcista dentro del IB y barra interior; y ruptura fallida del IB que cierra de
     vuelta dentro del IB. Registra `OpeningType`, `OtfDirection`/`OtfCount`,
     `Phase`, `BalanceHigh`/`BalanceLow`, `NormalVariation` y `DayType`.

## 2. Resultado de los diagnósticos

### P-18 / P-19

| Sesión previa | Toque | P-18 | P-19 | ¿Excepción estrecha? |
|---|---|---|---|---|
| Amplia 275 pts | Ninguno | PENDIENTE | no aparece | No |
| Amplia 275 pts | PH | CUMPLIDO | PENDIENTE | No |
| Amplia 275 pts | PL | CUMPLIDO | PENDIENTE | No |
| Amplia 275 pts | Ambos | CUMPLIDO | CUMPLIDO | No |
| Estrecha 144.75 pts | Ninguno | PENDIENTE | no aparece | Sí |
| Estrecha 144.75 pts | PH | CUMPLIDO | PENDIENTE | Sí |
| Estrecha 144.75 pts | PL | CUMPLIDO | PENDIENTE | Sí |
| Estrecha 144.75 pts | Ambos | CUMPLIDO | CUMPLIDO | Sí |

Original y AI SCENARIOS coinciden en P-18, P-19 y proyecciones en todos los casos.
La bandera de sesión estrecha no altera el Core (sigue sin aplicar la excepción).

### OTF y Fase de Mercado dentro del IB

- **Consolidación + OTF dentro del IB:** con IB 20060–20200, tras una bajada el Core
  marca `OTF=Up x2` y `Phase=TrendUp` con el rango RTH todavía dentro del IB
  (`RTH=[20060,20200]`). Al cerrarse una barra interior pasa a `Phase=Balance`
  (`OTF=None x0`, `Balance=[20110,20199]`). `OpeningType=OpenDriveUp`,
  `NormalVariation=False`, `DayType=Normal`.
- **Ruptura fallida del IB:** mecha por encima de IBH (20215 sobre 20200) que cierra
  dentro del IB; al final `OTF=Down x3`, `Phase=TrendDown`, todos los cierres dentro
  del IB. `OpeningType=OpenDriveUp`, `NormalVariation=False`, `DayType=Normal`.
- Original y AI SCENARIOS coinciden barra por barra. Es comportamiento del Core
  actual: se documenta y no se corrige.

## 3. Verificación ejecutada en esta máquina

Se encontró el SDK .NET 10 en `C:\Users\elsa_\.dotnet` y ATAS X en
`C:\Program Files\ATAS X`.

| Comprobación | Resultado |
|---|---|
| `dotnet build AIScenarios/AIScenarios.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | Correcta, 0 avisos, 0 errores |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release` | `passed: 475, failed: 0` |
| `dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release` | `passed: 93, failed: 0` |
| `git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist` | vacío |

Paridad 70 %: 0 diferencias en los 11 fixtures sintéticos (8 de P-18/P-19, 2 de IB y
1 de perfil OVN), comprobados barra por barra. Diferencias observadas 68 % vs 70 % en
estos fixtures: 0 (el informe de diferencias con perfiles de volumen más ricos es
del Hito 4).

Nota: los proyectos de prueba son ejecutables de consola, no usan un framework de
pruebas; se ejecutan con `dotnet run`, no con `dotnet test`.

## 4. Comandos para validar en local

```bash
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
dotnet build DeepTradesOrderFlow.csproj -c Release
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests -c Release
dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release
git diff -- SessionIntelligence/src SessionIntelligence/tests SessionIntelligence/dist
```

El último comando debe salir vacío. Si `dotnet` no está en el `PATH`, usar la ruta
completa del SDK (`C:\Users\elsa_\.dotnet\dotnet.exe`).

## 5. Archivos

- `DeepTradesOrderFlow.csproj` (exclusión de `AIScenarios\**`).
- `AIScenarios/AIScenarios.csproj`.
- `AIScenarios/src/AIScenariosIndicator.cs`.
- `AIScenarios/src/AIScenariosSpec.cs`.
- `AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj`.
- `AIScenarios/tests/AIScenarios.Tests/Program.cs`.
- `AIScenarios/docs/07-hito1-informe.md` (este archivo).
- `AIScenarios/README.md`, `README.md`, `EQUIPO/CANAL.md` (estado y registro).

## 6. Pendiente para el Hito 2 (no implementado)

- `AtasCandleReader`, `SessionCandleFactory`, `OrderFlowBar` y `DataQuality`.
- Interfaz de Order Flow con fixtures sintéticos (Bid/Ask/Delta; `orderFlowAvailable`).
- Contrato JSON `EventContract` y `ParitySnapshotWriter` (plan `06`).
- No se tocaron `SessionIntelligence/src`, `tests` ni `dist`.
