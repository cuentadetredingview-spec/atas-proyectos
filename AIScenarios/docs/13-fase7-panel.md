# 13 — Fase 7: panel de AI SCENARIOS (primer paso)

**Estado:** hecho el primer paso (panel de contexto en el gráfico). El resto de
la Fase 7 (capas del gráfico: niveles, zonas, entradas, stops, objetivos) sigue
pendiente.

**Actualización 2026-12-21:** el usuario pidió no otro dashboard. El panel queda
opcional y apagado por defecto (`ShowDashboard = false`); la vista principal es
el gráfico con la zona de entrada, el objetivo y el stop del setup activo
(`SetupOverlay` + `EntryProjector`, ver `docs/16-proyeccion-entradas.md`).

## 1. Qué se hizo

Hasta ahora el indicador `AI SCENARIOS` solo calculaba y escribía el volcado
diagnóstico; no dibujaba nada en el gráfico. Este paso conecta el estado del
Core enlazado con un panel propio:

| Archivo | Responsabilidad |
|---|---|
| `src/Presentation/PanelModel.cs` | Construye las secciones del panel (sin tipos de ATAS): estado, rangos, contexto, probabilidades, objetivos y proyecciones. Usa los mismos constructores que `ParitySnapshotWriter`, así el panel y el JSON muestran los mismos datos. |
| `src/Presentation/DashboardRenderer.cs` | Dibujo con OFT: cabecera `AI SCENARIOS`, tarjetas por bloque, insignias, barras de probabilidad, recorte y scroll con la rueda dentro del panel. |
| `src/AIScenariosIndicator.cs` | Ajustes del grupo `Panel`, `OnRender` (construye el texto una vez por cálculo) y `ProcessMouseWheel` para el scroll. |

## 2. Ajustes nuevos del indicador

| Ajuste | Grupo | Por defecto |
|---|---|---|
| `ShowDashboard` (Mostrar panel) | Panel | `true` |
| `DashboardCorner` (Esquina del panel) | Panel | `TopRight` |
| `DashboardFontSize` (Tamaño de letra del panel) | Panel | `9` |
| `ShowStatusBlock`, `ShowRangesBlock`, `ShowContextBlock`, `ShowTargetsBlock`, `ShowProbabilitiesBlock`, `ShowProjectionsBlock` | Panel | `true` |
| `ShowProjectionLayer` (flechas de proyección en el gráfico) | Panel | `true` |

Cada bloque se puede apagar por separado. El panel se dibuja sobre el panel de
precio del gráfico (`DenyToChangePanel = true`), igual que Session Intelligence.

## 3. Proyección actual y flechas en el gráfico (ampliación 2026-12-20)

El bloque `PROYECCIÓN ACTUAL` va primero en el panel y responde a «qué proyecta
ahora el sistema o por qué no proyecta»:

- Con RTH abierta lista las proyecciones activas del Core (`P-14`, `P-15`, `P-16`,
  `P-17`, `P-18`, `P-19`, `P-20`, `P-21`, `P-22`, `T-01`) con nivel, precio,
  probabilidad y dirección (`▲`/`▼`).
- Sin RTH abierta dice `SIN PROYECCIÓN AÚN / ESPERANDO RTH` con la nota
  «Se activan al abrir RTH (09:30 NY)» y una vista previa de lo que el Core
  creará al abrir: `P-14` (ONH/ONL, 97 %) si el OVN está cerrado y `P-18`
  (PH/PL, 76 %) si existe RTH previa. La vista previa no crea proyecciones.
- Siempre muestra `ENTRADAS: WAIT / NO TRADE` con la insignia `SIN REGLA`:
  el motor de entradas (Fase 5) aún no existe.
- Si no hay probabilidades del catálogo, el bloque `PROBABILIDADES` explica el
  motivo (`SIN PROBABILIDADES AÚN / ESPERANDO RTH` o sin condiciones aplicables)
  en lugar de desaparecer.

`ProjectionOverlay` dibuja en el gráfico una flecha discontinua desde el último
precio hasta cada proyección activa (máximo 6, primero las primarias), con su
etiqueta `P-18 PH 76%`. Se apaga con `ShowProjectionLayer`. Solo dibuja
proyecciones activas; las alcanzadas o descartadas quedan en el panel.

## 4. Prueba real en ATAS (2026-12-20)

- `ecenariosmnq` (MNQ 1m, 1380 barras, datos demo): `AI SCENARIOS` y
  `Session Intelligence` visibles en el gráfico.
- La captura del MCP muestra el panel `AI SCENARIOS` en la esquina superior
  derecha con los bloques `ESTADO DEL MERCADO`, `RANGOS DE SESIÓN`,
  `CONTEXTO DE MERCADO`, `PROBABILIDADES` (y objetivos/proyecciones más abajo,
  alcanzables con la rueda del ratón).
- Valores: `INSTRUMENTO MNQ`, `SESIÓN CERRADA`, `HORA NUEVA YORK 16:59`,
  `ONH/ONL 27644.00 / 27370.75`, `IBH/IBL 27798.50 / 27518.75`,
  `ORBH/ORBL 27760.25 / 27518.75`, `POC OVN 27430.00`, `POC RTH 28050.00`,
  `VAH RTH 28132.00`, `VAL RTH 27743.25` (68 %), `DÍA NORMAL SÍ`.
- `dotnet build AIScenarios/AIScenarios.csproj -c Release`: 0 avisos, 0 errores.
- Arnés: `passed: 265, failed: 0` (8 comprobaciones nuevas de `PanelChecks`).
- Segunda prueba (mismo día, 18:42 NY, sesión OVN del domingo): el panel muestra
  `PROYECCIÓN ACTUAL` con `SIN PROYECCIÓN AÚN / ESPERANDO RTH`, vista previa
  `P-18 PH 28134.00 76 %` y `P-18 PL 27518.75 76 %` (el OVN aún no está cerrado,
  por eso `P-14` no aparece todavía) y `ENTRADAS: WAIT / NO TRADE / SIN REGLA`.
  `dotnet build AIScenarios/AIScenarios.csproj -c Release`: 0 avisos, 0 errores.
  El proyecto de pruebas compila con 0 avisos; la ejecución del arnés quedó
  bloqueada ese día por el Control de Aplicaciones de Windows
  (`0x800711C7`), no por el código.

## 5. Ampliación con la Fase 3 (2026-12-20)

- El panel añade el bloque `ESCENARIOS` después de `PROYECCIÓN ACTUAL`
  (`ShowScenariosBlock`, por defecto activado). Muestra régimen, inventario OVN
  con insignia `PROVISIONAL`, y una fila por escenario con dirección, regla,
  nivel, precio, cifra de referencia, estado y nota de condiciones. Detalle en
  [`14-fase3-contexto-escenarios.md`](14-fase3-contexto-escenarios.md).
- La nota de cada fila usa todo el ancho de la tarjeta, para que se lean
  `R-10 SIN REGLA` y `M-02 SIN REGLA` sin cortar.
- Ajustes nuevos del grupo `Contexto`: las tres tolerancias provisionales del
  clasificador OVN.

## 6. Pendiente

- Capas del gráfico (niveles, zonas, entradas, stops, objetivos) y el resto de
  los motores (entradas Fase 5, IA Fase 6).
- El dashboard usa los bloques del Core enlazado más los bloques propios de
  contexto y escenarios; los de entradas y explicación de IA llegan con las
  fases siguientes.
