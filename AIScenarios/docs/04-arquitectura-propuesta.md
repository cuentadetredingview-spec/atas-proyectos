# 04 — Arquitectura propuesta de AI SCENARIOS

Diseño para las fases 2 a 8. Es una propuesta técnica; no hay código todavía.
Los parámetros confirmados están en [`05-material-pendiente.md`](05-material-pendiente.md)
y el plan detallado de la Fase 2 en [`06-plan-fase2.md`](06-plan-fase2.md).

## 1. Principio

Dos motores separados que nunca se mezclan:

1. **Motor de reglas (determinista).** Decide qué condiciones se cumplen con datos
   verificables. Misión: contexto, escenarios, zonas, setups. Sin red.
2. **Motor de IA (interpretación).** Explica, compara, detecta contradicciones y
   resume. Solo recibe el resultado estructurado del motor de reglas. No calcula
   precios ni probabilidades. Si falta información, lo dice.

Toda salida de los dos motores lleva **trazabilidad**: `ruleIds`, `snapshotBar`,
`price`, `source` (dato observado / regla documentada / interpretación).

## 2. Módulos (en `AIScenarios/src/`)

| Módulo | Responsabilidad | Depende de ATAS |
|---|---|---|
| `Core/` (enlazado) | `SessionEngine`, `SessionSnapshot`, `MarketContextEngine`, `ProbabilityEngine`, `ProjectionEngine`, `TargetEngine` del original | No |
| `Market/` | Capa de datos propia: barras y volumen por precio con `Ask`/`Bid`/`Delta`, velas de 30 m y 5 m, calendario (festivo/cierre temprano), estado de calidad | Sí (solo el lector) |
| `Method/` | Reglas documentadas que el original no tiene: migración de valor, aceptación/rechazo, exceso, poor/weak high-low, regla del 50 %, HVN/LVN, corrección de inventario, ventana de liquidación | No |
| `OrderFlow/` | Delta por barra, delta acumulado (CVD), delta flip, divergencia, absorción (pide agresión y respuesta del precio en el contexto de un nivel), agotamiento. Cada señal exige ubicación y contexto | No |
| `Context/` | `ContextInterpreter`: convierte snapshot + reglas en una **lectura de contexto** (régimen, sesgo, tipo de jornada, ubicación, alineación 30m/5m/1m, contradicciones) | No |
| `Scenarios/` | `ScenarioEngine`: familias, ciclo de vida, condiciones, invalidación, objetivos | No |
| `Entries/` | `EntryProjector`: nivel A (zonas) y nivel B (setups completos) | No |
| `Reasoning/` | Cliente de IA (HTTP configurable), paquete de contexto, caché por evento, guardas de datos y trazabilidad | No (HTTP asíncrono) |
| `Events/` | Detectores de cambio (nivel roto, recuperado, cambio de estructura/OTF/dirección, extensión cumplida, absorción, confirmación, invalidación) para disparar recálculo y IA solo cuando aporta | No |
| `Presentation/` | `DashboardBuilder` propio (tarjetas, colores semánticos) y `ChartLayers` (zonas, entradas, stops, objetivos, etiquetas) con interruptores por capa | Sí (dibujo) |
| `AIScenariosIndicator.cs` | Ajustes `[Display]`, `OnCalculate`, `OnRender`, `ProcessMouseWheel`. Sin lógica | Sí |

Regla de estilo: toda la lógica en `src/` sin tipos de ATAS, testeable en consola,
como en el proyecto original.

## 3. Interpretación del contexto (Fase 3)

Salida `MarketReading` (todo derivado de datos, cada campo con su fuente):

- **Régimen:** tendencia alcista / bajista / balance / indeterminado.
  - Estructura 30m: `MarketPhase`, `OtfDirection`/`OtfCount` (snapshot original).
  - Regla del manual: migración de área de valor entre sesiones (pendiente de definir
    con el usuario: comparar POC/VA de hoy contra ayer) y superposición de valor.
  - Inside bar → balance.
- **Apertura:** dentro/fuera del rango previo, tipo de apertura, inventario OVN,
  GAP/Half GAP, corrección de inventario 75 % (si OVN desequilibrado).
- **Tipo de jornada:** Normal Variation (3 filtros), Normal Day, Neutral Day (sin
  regla → no se afirma), Trend Day (al cierre).
- **Ubicación:** precio vs. ONH/ONL, IBH/IBL, ORBH/ORBL, PH/PL, POC/VAH/VAL (OVN y
  RTH), GAP/HG; dentro de valor / fuera de valor / en extremo / en zona vacía.
- **Alineación de temporalidades:** 30m (estructura), 5m (movimiento), 1m
  (ejecución). Regla: la temporalidad menor no anula la mayor; se marca
  `ALINEADO`, `CONTRADICCION` o `INDETERMINADO`.
- **Calidad de datos:** barra vieja, sesión cerrada, cambio de instrumento,
  temporalidad insuficiente, sin volumen por precio, inconsistencia de ajustes.

Cada campo es un `enum` o un número. El texto solo aparece en presentación/IA.

## 4. Escenarios (Fase 4)

### Modelo

```text
Scenario
  id                único y estable (dirección + familia + nivel + sesión)
  family            (ver abajo)
  direction         LONG | SHORT | NEUTRAL
  originContext     qué condiciones del MarketReading lo crearon (IDs)
  level / zone      precio o rango de interés
  neededConditions  lista de condiciones necesarias con su regla y estado
  confirmations     obtenidas / pendientes (con regla)
  entryZone         nivel A
  entry / stop / targets  nivel B (solo si CONFIRMED/ENTRY ACTIVE)
  invalidation      condición y nivel que rompe la hipótesis
  state             DETECTED → DEVELOPING → WAITING CONFIRMATION → CONFIRMED →
                    ENTRY ACTIVE → COMPLETED | INVALIDATED | EXPIRED
  lastReason        por qué cambió de estado
  updatedAt         barra/hora NY
  evidence          reglas + valores que respaldan
```

### Familias con respaldo en el manual

- **LONG:** continuación alcista (pullback corto en tendencia, breakout solo en
  tendencia), ruptura y aceptación (IBH/ONH/PH), retesteo de nivel, rechazo de
  precios inferiores / fallo de ruptura bajista (liquidación en tendencia alcista),
  absorción/agotamiento vendedor en extremo, recuperación de nivel, reversión desde
  extremo agotado (21 %/28 %/11 % con sus condiciones).
- **SHORT:** espejo de las anteriores.
- **BALANCE / NEUTRAL:** rotación dentro del valor, rechazo de VAH/VAL, reversión a
  la media (GAP/POC), reacción en LVN, fallo de ruptura, formación de nuevo balance.

Las condiciones de cada familia salen del catálogo de reglas y del manual; lo que
no tenga regla escrita se muestra como `SIN REGLA` y el escenario no pasa de
`DETECTED`.

### Transiciones

- `DETECTED`: existe contexto + nivel, falta medir más.
- `DEVELOPING`: el precio se acerca / crea estructura preliminar.
- `WAITING CONFIRMATION`: se cumple parte; falta una confirmación concreta (regla + Order Flow).
- `CONFIRMED`: todas las condiciones necesarias son verdaderas.
- `ENTRY ACTIVE`: hay gatillo válido según regla (y, si corresponde, confirmación de Order Flow).
- `COMPLETED`: objetivo alcanzado.
- `INVALIDATED`: precio acepta más allá del nivel de invalidación (regla M-02 a definir).
- `EXPIRED`: cambia la sesión, el contexto o el tiempo máximo.
- `INVALIDATED`/`EXPIRED` no vuelven a activo: se crea un escenario nuevo si hay contexto.
- Sin duplicados: clave única por nivel + familia + sesión; se actualiza el existente.
- La IA puede explicar y ordenar, pero **no** cambia el estado.

## 5. Entradas (Fase 5)

- **Nivel A — OPPORTUNITY ZONES:** rango/zona con dirección, nivel de interés,
  condición que debe ocurrir, confirmación requerida y nivel de invalidación.
  Nunca se etiqueta como entrada confirmada.
- **Nivel B — COMPLETE TRADE SETUPS:** solo con escenario `CONFIRMED` o
  `ENTRY ACTIVE`. Incluye dirección, entrada/rango, stop por invalidación
  estructural (no distancia arbitraria), objetivo 1/2/final según niveles o
  extensiones documentadas, R:R calculado (no forzado), confirmación, invalidación
  y justificación con IDs de regla.
- Si no hay setup respaldado: `WAIT / NO TRADE` con el motivo.
- El cálculo no envía órdenes.

## 6. Motor de IA (Fase 6)

- Entrada: JSON estructurado con `MarketReading`, escenarios, eventos de cambio,
  probabilidades con su texto original y condición, calidad de datos.
- Salida esperada (validada por esquema): resumen corto, escenario principal y
  alternativo, qué falta, qué invalida, qué cambió desde la evaluación anterior.
- Validación posterior: la IA no puede citar precios/niveles que no estén en la
  entrada; si lo hace, se rechaza la respuesta.
- Proveedor: pendiente de elegir en Fase 6; la clave irá en configuración local, nunca
  en el repositorio.

## 7. Interfaz (Fase 7)

- Paleta del proyecto (fondo `#11151D`, verde `#20C997`, rojo `#F05B70`, azul
  `#659BFF`, ámbar `#E5B85C`). Nombre: **AI SCENARIOS**.
- Dashboard con 5 bloques: MARKET CONTEXT, ACTIVE SCENARIOS, ENTRY CONDITIONS,
  TARGETS, AI EXPLANATION (+ estado de calidad de datos).
- Gráfico con capas ocultables: zonas LONG/SHORT, entradas potenciales, entradas
  confirmadas, stop, objetivos, invalidación, etiquetas de estado.
- No repetir los niveles que ya dibuja el original.

## 8. Seguridad y calidad (transversal)

- Datos faltantes/viejos, sesión cerrada, cambio de instrumento o temporalidad,
  festivos, contradicción entre temporalidades, niveles imposibles, escenarios
  duplicados, reinicio: cada caso suspende las proyecciones afectadas y muestra el
  motivo.
- Nunca se presenta `CONFIRMED` sin que todas las condiciones necesarias sean
  verdaderas y verificables.
- Las estadísticas del curso se muestran con su fuente y condición; las de AI
  SCENARIOS (si se crean) se validarán con datos fuera de muestra y se mostrarán en
  columna aparte.

## 9. Orden de trabajo previsto

1. Fase 2: proyecto `AIScenarios` + capa de datos + prueba de paridad con el original.
2. Fase 3: `MarketReading` + pruebas de casos históricos.
3. Fase 4: `ScenarioEngine` (primero familias con regla completa; el resto como `SIN REGLA`).
4. Fase 5: `EntryProjector`.
5. Fase 6: `Reasoning` con esquema y trazabilidad.
6. Fase 7: presentación.
7. Fase 8: pruebas históricas, casos límite, rendimiento en ATAS.
