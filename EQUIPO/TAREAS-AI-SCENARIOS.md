# Tareas — AI SCENARIOS (para el compañero)

**Fecha:** 2026-12-21
**Rama:** `feat/ai-scenarios-fase2` (último commit integrado: `fc85136`)
**Regla que no se rompe:** no tocar `SessionIntelligence/src`, `tests` ni `dist`.
No hay llamadas a IA ni envío de órdenes. Si falta un dato o una regla: mostrar
`INDETERMINADO`, `WAIT / NO TRADE` o `SIN REGLA`; nunca inventar precios,
probabilidades ni reglas.

## 0. Acuerdo con el usuario (leer primero)

El usuario **no quiere una segunda tabla de datos**. La tabla existente es la de
Session Intelligence. AI SCENARIOS debe leer esos datos y proyectar en el
gráfico:

1. **Zona de entrada** (dónde entraría la hipótesis).
2. **Objetivo** (hasta dónde podría llegar, con la cifra del catálogo si existe).
3. **Stop / invalidación** (dónde se rechaza la hipótesis).

Ejemplo del usuario: «el indicador de sesiones rompió el high de overnight;
entonces proyecto una entrada por esta zona, según las estadísticas debería
llegar hasta acá, y la hipótesis se rechazaría aquí».

## 1. Estado actual (commit `fc85136` del compañero)

- `ShowDashboard` queda **apagado por defecto**; el panel antiguo se conserva solo
  como opción (sigue mostrando los bloques del Core si se activa).
- `ProjectionOverlay` (flechas) se sustituyó por **`SetupOverlay`**: dibuja zona
  de entrada, línea de objetivo y línea de stop del setup principal.
- **`EntryProjector`** (Fase 5, Nivel A) usa los escenarios activos del Core
  (`WAITING CONFIRMATION` / `CONFIRMED` / `ENTRY ACTIVE`):
  - Zona de entrada: último cierre ± `EntryZoneTicks` (4 ticks por defecto,
    PROVISIONAL, rango 0–20).
  - Objetivo: primer objetivo no alcanzado del Core.
  - Stop: nivel observado más cercano de `MarketReading.Levels` al otro lado de
    la zona (no es una regla M-02; R-10 y M-02 siguen `SIN REGLA`).
  - Riesgo, objetivo y R:R calculados sin forzar precios.
- Contrato de eventos: `scenarios[].entryZone/entry/stop` y `entries.levelA`
  (`PROJECTED`, `confirmed: false`); `entries.levelB` sigue `null`.
- Documento de referencia: `AIScenarios/docs/16-proyeccion-entradas.md`.
- Pruebas del commit: 22 comprobaciones nuevas en `EntryChecks`, arnés 411/0.

## 2. Verificar en ATAS (primero, bloquea lo demás)

No se pudo ver el dibujo en un gráfico real. Pasos:

1. Compilar: `dotnet build AIScenarios/AIScenarios.csproj -c Release`
   (0 errores, 0 avisos). Copiar
   `AIScenarios/bin/Release/net10.0-windows/AIScenarios.dll` a
   `%APPDATA%\ATAS X\Indicators\` y recargar extensiones.
2. Abrir MNQ 1m (o NQ) con **Session Intelligence** y **AI SCENARIOS**.
   Confirmar que AI SCENARIOS **no** muestra tabla por defecto (solo dibujo).
3. En una RTH con un escenario activo (toque de ONH/ONL, PH/PL, IBH/IBL):
   ver la zona de entrada, la línea de objetivo y la línea de stop con sus
   etiquetas y distancias; confirmar que el stop es un nivel real del gráfico.
4. Revisar solape de etiquetas, ancho del texto, zoom, cambio de temporalidad y
   que el panel opcional (si se activa) no tape las zonas.
5. Activar `Mostrar panel (opcional)` y comprobar el bloque `ENTRADAS`.
6. Revisar el log de ATAS: sin errores ni avisos de `AIScenarios`.
7. Reportar en `EQUIPO/CANAL.md`: versión de ATAS, instrumento, temporalidad,
   hora NY, qué esperaba y qué vio (regla 4 del canal).

## 3. Decisiones de reglas que faltan (pedir al usuario / material del curso)

No programar sin definición. Hoy están marcadas `PROVISIONAL` o `SIN REGLA`:

- **M-02 (invalidación estructural):** el stop actual es un nivel observado de
  apoyo/resistencia, no la regla de invalidación. Falta la regla del curso
  (¿cierre, mecha, ticks de tolerancia, plazo?).
- **R-10 (confirmación de entrada):** sin umbral numérico. Por eso ninguna
  hipótesis pasa de zona (Nivel A) a setup confirmado (Nivel B) y `levelB`
  sigue `null`.
- **Zona de entrada (ticks):** 4 ticks por defecto; calibrar con datos reales
  (Issue #1).
- **C-05 (migración del área de valor):** sin regla; necesaria para régimen.
- **C-10 (Neutral Day):** mecánica definida; faltan porcentajes y condición
  final (Sesión 4 Parte 2).
- **P-09 (Open Auction):** cifra estimada 45 %; falta Sesión 3 Parte 2.
- **R-12 / OVN:** calibrar exceso, inventario OVN y tolerancias (Issue #1).
- **Order Flow (Bid/Ask/Delta):** confirmar disponibilidad real en ATAS
  (Issue #3). Solo métrica informativa; no filtro duro.

## 4. Implementar Nivel B (setups completos) cuando existan R-10 y M-02

En `src/Entries/`:

1. Gatillo válido (R-10) y estado `CONFIRMED` / `ENTRY ACTIVE` solo con todas
   las condiciones verdaderas y verificables.
2. Stop por invalidación estructural (M-02), no por nivel observado genérico.
3. Objetivo T1 / T2 / final desde niveles o extensiones existentes del Core;
   R:R calculado, no forzado.
4. `entries.levelB` con el setup completo y su trazabilidad (`ruleIds`, barra,
   precio, fuente por campo).
5. Si no hay setup respaldado: `WAIT / NO TRADE` con motivo.
6. Pruebas en `EntryChecks.cs` para cada caso y estado.

## 5. Leer la tabla existente sin divergencias

Hoy AI SCENARIOS enlaza el Core (`SessionIntelligence/src/Core/*.cs`) y recalcula
con perfil propio: **68 %** de valor frente al **70 %** del original. Eso ya
produce diferencias esperadas en VAH/VAL (docs/11). Para que los niveles y
proyecciones coincidan con la tabla que el usuario ve:

- Decidir con el usuario: (a) igualar el perfil al del indicador original,
  (b) leer el snapshot del indicador Session Intelligence en el mismo gráfico, o
  (c) mostrar en la tabla/leyenda la fuente y el porcentaje.
- Documentar la decisión y añadir una prueba de paridad de niveles contra el
  panel a la misma hora NY.

## 6. Fase 6 — Motor de IA (después de Nivel B)

- Cliente HTTP configurable y paquete de contexto desde el contrato existente.
- La IA solo explica, ordena y resume; no calcula precios ni probabilidades.
- Validar que la respuesta no cite niveles ausentes en la entrada; si lo hace,
  rechazarla.
- Clave solo en configuración local, nunca en el repositorio.

## 7. Fase 8 — Pruebas y rendimiento

- Replay histórico sobre RTH completas y OVN (como el del 2026-12-21): apertura,
  ruptura, objetivo alcanzado, invalidación y cierre.
- Casos límite: sin datos, gráfico de 60 min, sesión cerrada, festivo, cambio de
  instrumento, reinicio, retick de la barra en curso.
- Rendimiento del overlay con varias hipótesis y gráfico con muchas barras.
- Mantener `0` avisos / `0` errores en Release y el arnés en verde.

## 8. Limpieza pendiente

- El panel opcional (apagado por defecto) todavía contiene los bloques que
  copian la tabla de Session Intelligence y los ajustes `Show*Block` en el
  indicador. Decidir si se eliminan o se dejan solo para diagnóstico; si se
  quedan, renombrar el grupo para que no parezca la vista principal.
- Los grupos `Contexto` y `Método (informativo)` siguen en el indicador y
  alimentan `ContextInterpreter` / `MethodEngine`; verificar que no se dupliquen
  lecturas con la tabla original.
- `docs/13-fase7-panel.md` y `docs/15-fase3-reglas-informativas.md` describen
  partes del panel anterior; actualizar cuando se cierre el rediseño.
- `ScenarioEngine` sigue alimentando `EntryProjector` y el contrato; mantener la
  coherencia entre estados de escenario y setups proyectados.

## 9. Cómo compilar y probar

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet build AIScenarios/AIScenarios.csproj -c Release
dotnet build AIScenarios/tests/AIScenarios.Tests/AIScenarios.Tests.csproj -c Release
dotnet AIScenarios/tests/AIScenarios.Tests/bin/Release/net10.0/AIScenarios.Tests.dll
```

`AIScenarios.Tests` es un ejecutable de consola: **`dotnet test` no lo ejecuta**.
Código de salida 1 = alguna comprobación falló. Si Control de Aplicaciones de
Windows bloquea el ejecutable o el DLL de paridad (`0x800711C7`), compilar y
ejecutar en una carpeta temporal fuera del proyecto.

## 10. Estado de esta ronda

| Comprobación | Resultado |
|---|---|
| `AIScenarios.csproj` Release (esta máquina) | 0 avisos, 0 errores |
| Arnés `AIScenarios.Tests` en esta máquina | **bloqueado por Control de Aplicaciones** (`0x800711C7`) al cargar el DLL de paridad; el commit `fc85136` reporta `411/0` |
| `EntryChecks` | 22 comprobaciones |
| `SessionIntelligence/src`, `tests`, `dist` | sin cambios |
| Prueba visual en ATAS | **pendiente** (tarea 2) |
