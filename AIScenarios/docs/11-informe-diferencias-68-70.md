# 11 — Informe de diferencias 68 % vs 70 %

**Fecha:** 2026-12-19
**Rama:** `feat/ai-scenarios-fase2`.
**Origen:** salida del arnés `AIScenarios/tests/AIScenarios.Tests` (sección
`68 % vs 70 % differences`). Reproducible con los 29 fixtures sintéticos actuales.

## 1. Qué se compara

- **Referencia:** `SessionSpec.Default` (Área de Valor 70 %, parámetros del original).
- **Producción:** `AIScenariosSpec.Build()` (Área de Valor 68 %, resto igual).
- En cada barra de cada fixture se comparan:
  - todos los campos públicos de `SessionSnapshot`;
  - targets (`TargetEngine`), probabilidades (`ProbabilityEngine`), proyecciones
    (`ProjectionEngine`) y dashboard (`DashboardBuilder`), serializados con
    `ParitySnapshotWriter.Serialize`.
- Esta diferencia es **esperada** y no es un fallo de paridad. La paridad con el
  original se comprueba aparte con el perfil de 70 % y el DLL original: 0 diferencias.

## 2. Resultado observado

De los 29 fixtures, **27 no muestran diferencias** entre 68 % y 70 %. Solo dos
fixtures con perfil de volumen rico muestran diferencias:

| Fixture | Barras con diferencia | Campos de `SessionSnapshot` que cambian | Otros bloques que cambian |
|---|---|---|---|
| `Rollover-OVN-RTH` | 0–11 (12 barras) | `PreviousValueAreaHigh`, `RthValueAreaHigh` | `TargetLevel`, `Dashboard` |
| `RichProfile` | 0–8 (9 barras) | `PreviousValueAreaLow`, `RthValueAreaLow`, `ValueAreaLow` | `TargetLevel`, `Dashboard` |

Total: 21 barras con diferencia. Campos y bloques afectados en todos los fixtures:
`SessionSnapshot.PreviousValueAreaHigh`, `SessionSnapshot.PreviousValueAreaLow`,
`SessionSnapshot.RthValueAreaHigh`, `SessionSnapshot.RthValueAreaLow`,
`SessionSnapshot.ValueAreaLow`, `TargetLevel`, `Dashboard`.

## 3. Ejemplos concretos

### `RichProfile`

Perfil de 5 precios (20000–20004) con volúmenes `22, 10, 30, 20, 20` (total 102).
POC = 20002 (sin cambio).

- 68 %: objetivo 69,36; acumulado 30 + 20 + 20 = 70 → área de valor **20002–20004**.
- 70 %: objetivo 71,40; el acumulado 70 no basta y añade 20001 → área de valor
  **20001–20004**.
- El mismo perfil se usa en OVN, RTH actual y RTH previo: cambia el límite inferior
  del área de valor (`ValueAreaLow`, `RthValueAreaLow`, `PreviousValueAreaLow`).
- Los targets derivados del VAL y el texto del dashboard cambian con ese nivel.

### `Rollover-OVN-RTH`

Perfil uniforme de 5 de volumen en cada precio de 19900 a 20175 (276 niveles).
POC = 19900 (sin cambio).

- 68 %: área de valor hasta **20087**.
- 70 %: área de valor hasta **20093**.
- Cambia el límite superior (`PreviousValueAreaHigh` y `RthValueAreaHigh` del día
  con perfil); targets y dashboard derivados cambian con ese nivel.

## 4. Qué no cambió en estos fixtures sintéticos

- POC (OVN, RTH y día previo).
- Cierre previo.
- Forma del perfil OVN (`OvernightShape`).
- Tipo de apertura (`OpeningType`) y contexto de 30 min (OTF, fase, tipo de día).
- Probabilidades del curso (`CourseStat`) y proyecciones (`Projection`) en estos
  datos. El plan prevé que puedan cambiar con datos más ricos; aquí no se observó
  ninguna diferencia y no se fuerza ninguna.

Estas diferencias se recalcularán con los 10 días históricos de NQ cuando estén
disponibles (Issue #1). No se cambia el Core ni se presenta el 68 % como cifra del
curso distinta de la decisión ya documentada en `05-material-pendiente.md`.

## 5. Comprobaciones automáticas del informe

- Las diferencias 68 % vs 70 % se limitan a valores de área de valor, niveles
  derivados, targets, proyecciones o dashboard.
- El perfil sintético rico muestra al menos una diferencia esperada.
- POC y cierre previo no cambian.

## 6. Reproducir

```bash
dotnet run --project AIScenarios/tests/AIScenarios.Tests -c Release
```

La sección `== 68 % vs 70 % differences ==` lista, por fixture, las barras y los
campos afectados.
