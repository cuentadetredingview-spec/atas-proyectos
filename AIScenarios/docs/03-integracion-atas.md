# 03 — Integración con ATAS y con el indicador original

## 1. Lo que se verificó

- `SessionIntelligenceIndicator` no expone estado: `_snapshot`, `_targets`, `_stats`
  y `_projections` son privados. No hay eventos, propiedades estáticas ni exportación
  (`src/SessionIntelligenceIndicator.cs`).
- La API de ATAS verificada está en `SessionIntelligence/docs/03-datos-atas.md`
  (ATAS X, `ATAS.Indicators.dll` 8.0.15.656, .NET 10):
  `OnCalculate(bar, value)`, `GetCandle(bar)`, `IndicatorCandle` (OHLC, Volume, Bid,
  Ask, Delta, Ticks, `GetAllPriceLevels()`), `ChartInfo`, `InstrumentInfo`, dibujo con
  `OnRender` (Skia/OFT), `ProcessMouseWheel`.
- No hay un bus de eventos ni un almacén compartido documentado entre indicadores.
- El volumen por precio llega agregado por barra; no hay tape trade a trade.

## 2. Opciones evaluadas

| # | Opción | Ventaja | Problema | Veredicto |
|---|---|---|---|---|
| A | Leer por reflexión el estado privado de la otra instancia del indicador | Sin tocar el original | Frágil: depende de nombres privados, del orden de carga y de la versión; puede fallar en cualquier actualización | **Descartada** |
| B | Modificar Session Intelligence para publicar su snapshot (evento estático o archivo) | Fuente única directa | Viola la regla absoluta de no modificar el original; además acopla versiones | **Descartada** |
| C | Que AI SCENARIOS enlace **los mismos archivos de `SessionIntelligence/src/Core/`** como código fuente de solo lectura y alimente el mismo `SessionEngine` con las mismas velas de ATAS | Mismo cálculo determinista; cero cambios en el original; sin IPC; funciona con copiar un solo DLL | Duplica el cálculo (coste bajo: 14 520 barras ≈ 46 ms según el propio plan de pruebas); hay que comprobar igualdad exacta en Fase 2 | **ELEGIDA** |
| D | Proceso externo por archivo / pipe / HTTP | Desacopla y permite IA fuera de ATAS | El original no exporta nada; obliga a opción B o a duplicar igualmente el cálculo; añade latencia y puntos de fallo | Solo para la llamada al modelo de IA (Fase 6), no para datos de mercado |
| E | Recalcular todo desde cero con código nuevo | Independencia total | Riesgo de divergir del original y de inventar reglas | **Descartada** |

## 3. Diseño elegido para la Fase 2

```
┌──────────────────────────── ATAS X (un solo proceso) ────────────────────────────┐
│  SessionIntelligence.dll (original, sin tocar)    AIScenarios.dll (nuevo)         │
│  ────────────────────────────────────────────     ─────────────────────────────  │
│  SessionEngine ──► snapshot                        mismo SessionEngine (enlazado) │
│                                                     datos extra: Bid/Ask/Delta,   │
│                                                     HVN/LVN, exceso, calidad,     │
│                                                     calendario                    │
│                                                          │                        │
│                                                     ContextInterpreter ──► Scenarios ──► Entries │
│                                                                      │                 │
│                                                     AIReasoning ◄────┘ (opcional, evento)      │
│                                                     Dashboard + ChartRender (capas propias)    │
└───────────────────────────────────────────────────────────────────────────────────────────────┘
```

- `AIScenarios.csproj` incluirá `../SessionIntelligence/src/Core/*.cs` como
  `<Compile Include>` (enlace, no copia) y **no** incluirá `src/Chart` ni
  `SessionIntelligenceIndicator.cs`. `SessionIntelligence/` no se edita.
- AI SCENARIOS tendrá su propia clase `AIScenariosIndicator : Indicator` y sus
  propios ajustes.

### Cómo se verifica la igualdad exacta (Fase 2)

1. **Prueba de paridad sin ATAS:** alimentar dos motores (uno con el proyecto
   original y otro con AI SCENARIOS) con las mismas barras sintéticas y comparar
   `SessionSnapshot` campo por campo en cada barra. Debe dar 0 diferencias.
2. **Prueba de paridad en vivo:** en la misma máquina y gráfico, volcar a un archivo
   temporal una línea por barra con los niveles clave (ONH/ONL/IBH/IBL/ORBH/ORBL/PH/PL/PC/POC/VAH/VAL/GAP/HG, apertura, tipo de apertura, OTF, fase, tipo de día) desde
   AI SCENARIOS (modo diagnóstico) y comparar con los valores que muestra el panel de
   Session Intelligence en la misma hora NY. Es una comprobación manual con registro.
3. **Integridad:** marcar `stale` si la última barra tiene más de N minutos en sesión
   abierta, `SessionsValid = false`, `HasData = false` o `OpeningContextReliable = false`.

### Riesgos y controles

| Riesgo | Control |
|---|---|
| El proyecto original cambia `src/Core` y rompe la compilación de AI SCENARIOS | Enlazar por ruta, compilar en CI local antes de subir; la Fase 2 corre la batería de paridad |
| Ajustes distintos en los dos indicadores (por ejemplo RTH end) | AI SCENARIOS muestra su propio ajuste y avisa si los valores clave no coinciden con los del panel original |
| Gráficos de 60 min o más | La estructura queda `INDETERMINADO`; los escenarios estructurales se suspenden, no se inventan |
| Sin volumen por precio | Sin perfil OVN → inventario `Unknown`; las reglas que dependen de él quedan `NO APLICABLE` |
| Doble dibujo (original + AI SCENARIOS) | Capas de AI SCENARIOS ocultables y diseños que no repiten los niveles del original (solo zonas, entradas, stops y objetivos de escenario) |

## 4. IA y datos

- La IA **no** recibe tick a tick. Recibe un **paquete de contexto estructurado**
  (JSON con snapshot, reglas cumplidas, escenarios y su estado) solo cuando:
  - cambia una condición relevante (ruptura, recuperación, cambio de OTF/fase,
    extensión alcanzada, absorción, confirmación, invalidación), o
  - el usuario lo pide, o
  - pasa un intervalo mínimo configurable.
- Las reglas locales y deterministas se evalúan en cada barra/tick sin red.
- La llamada al modelo (Fase 6) se hace fuera del hilo de gráfico, con tiempo de
  espera, caché por evento y degradación limpia: si falla, el panel sigue mostrando
  el resultado del motor de reglas y marca la explicación como no disponible.
- Cada conclusión del motor de IA guarda las referencias (IDs de regla, campos del
  snapshot, precio, barra) que la respaldan.

## 5. Qué NO se verificó en esta auditoría

- Compilar AI SCENARIOS en esta máquina: **no hay .NET SDK** aquí. La compilación se
  probará en la máquina con SDK/ATAS.
- Qué trae exactamente la conexión del usuario en `IndicatorCandle.Delta` y
  `PriceVolumeInfo.Ask/Bid` para NQ/MNQ (depende del proveedor de datos). Se
  comprueba en Fase 2 con un volcado de una sesión.
