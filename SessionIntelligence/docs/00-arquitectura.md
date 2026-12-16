# 00 — Arquitectura

**Proyecto:** SESSION INTELLIGENCE — ATAS
**Versión del documento:** 7 (V4 parcial, T-01 contextual, motor condicional V4.4, proyecciones, UI 1.6.2)
**Entorno verificado:** ATAS X instalado en `C:\Program Files\ATAS X` (ensamblados del 28-oct), .NET SDK 10.0.405.

## 1. Regla de oro

La lógica no conoce la plataforma. Todo cálculo de sesiones, rangos, perfiles y
texto del dashboard vive en `src/Core` y no usa ningún tipo de ATAS. Solo
`src/Chart` y la clase del indicador tocan ATAS. Esto permite probar las reglas
en una consola sin abrir ATAS (`tests/SessionIntelligence.Tests`, 475 comprobaciones).

## 2. Módulos

El diseño del prompt (§2) se reparte así:

| Módulo del prompt | Estado | Dónde vive |
|---|---|---|
| A. Session Engine | **V1 hecho** | `src/Core/SessionEngine.cs`, `SessionClock.cs`, `SessionRange.cs` |
| B. Level Engine | **V1 parcial** (OVN, IB, ORB, PH/PL/PC, POC*) | `src/Core/SessionEngine.cs` + `src/Chart/ChartProjection.cs` |
| C. Market Context Engine | V1 mínimo (sesión, apertura dentro/fuera, inventario OVN) + V4 (tipo de apertura, OTF, fase inside bar, Normal Day, Normal Variation parcial) + movimiento inmediato 5m separado de la estructura 30m | `src/Core/ProfileClassifier.cs`, `MarketContextEngine.cs`, `DashboardBuilder.cs` |
| D. Probability Engine | V3: `ProbabilityEngine` lee el snapshot y devuelve las cifras del catálogo que aplican. Sin ATAS, sin estado | hecho |
| E. Scenario Engine | **V4.4**: eventos → escenario → probabilidad → objetivo; transiciones ONH/ONL 97→28, IBH/IBL 96→21 (`EXTREMO CONTRARIO`), PH/PL 76→11; filtros OVN 80–130 y Half GAP solo con apertura fuera del rango previo; estados | `src/Core/ProjectionEngine.cs` |
| F. Target Engine | V2 (manuales y por niveles) / V4.2 (extensiones del IB, T-01). Por escenario: pendiente | `src/Core/TargetEngine.cs` |
| F.2 Projection Engine | **V4.4 hecho**: eventos definidos → escenario + objetivo + probabilidad del catálogo + estado; sin asociaciones inventadas | `src/Core/ProjectionEngine.cs` |
| G. Chart Projection Engine | **1.6.2**: rectángulos, líneas finas, proyecciones, dos columnas de etiquetas y referencias de IB ocultas por defecto | `src/Chart/ChartProjection.cs`, `ChartOptions.cs`, `src/Core/LabelLayout.cs` |
| H. Dashboard Engine | **1.6.2**: panel modular compacto en español, tarjetas, insignias, barras de probabilidad, bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS`, secciones de estructura 30m / movimiento 5m y desplazamiento interno con rueda | `src/Core/DashboardBuilder.cs`, `DashboardModel.cs`, `src/Chart/DashboardRenderer.cs` |
| I. Configuration Engine | **V1 hecho** (5 grupos de ajustes) | `src/SessionIntelligenceIndicator.cs` |

`*` POC/VAH/VAL del **Overnight** ya se calculan (perfil por volumen). El value area
del RTH completo llega en V2.

## 3. Flujo

```
ATAS bar (IndicatorCandle)
   │  SessionIntelligenceIndicator.OnCalculate
   ▼
SessionCandle (Core, sin ATAS; niveles de volumen por precio en diferido)
   ▼
SessionEngine.Apply(bar)
   ├─ SessionClock: hora de barra → hora Nueva York (DST real), día RTH del bar
   ├─ DayState: OVN / ORB / IB / RTH / PREV + perfil OVN + gap + apertura
   └─ copia de seguridad del estado antes de cada barra (actualización repetible)
   ▼
SessionSnapshot  (inmutable, todo lo que se dibuja)
   ├─ TargetEngine.Build..     → objetivos manuales, por nivel y extensiones
   ├─ ProjectionEngine.Build   → proyecciones (evento, objetivo, probabilidad, estado)
   ├─ ChartProjection.Render   → rectángulos, niveles, proyecciones, columna de etiquetas
   └─ DashboardBuilder.Build   → filas de texto en español
        └─ DashboardRenderer.Render → panel por tarjetas
```

## 4. Clases

| Clase | Responsabilidad |
|---|---|
| `SessionSpec` | Todos los horarios, umbrales y modos. Configurable; sin estado. |
| `SessionClock` | Conversión a hora Nueva York con horario de verano y resolución del día RTH. |
| `SessionRange` | High/Low/Mid/Size de una ventana, con barras de inicio y fin. |
| `RangeSizeClassifier` | Clasifica tamaño: below normal / normal / above normal / large. |
| `ProfileClassifier` | POC, value area al 70 % y forma del perfil (D, P, b). |
| `MarketContextEngine` | Velas de 30 min: tipo de apertura (C-03), One Time Framing (C-07), fase / inside bar (C-04), rango de balance y Normal Variation parcial (C-08). También calcula el movimiento inmediato con velas de 5 min. |
| `HolidayCalendar` | Festivos de EE. UU. y cierres tempranos CME que no se usan como sesión de referencia (S-09). |
| `SessionEngine` | Máquina de estados por barra. Es el único módulo que acumula. |
| `SessionSnapshot` | Foto de todo lo calculado. Nadie dibuja leyendo el motor. |
| `ProjectionEngine` | Proyecciones sobre el gráfico: evento definido → objetivo + probabilidad del catálogo + estado (AMB-20). |
| `LabelLayout` | Coloca las etiquetas del gráfico en una columna sin solape; no mueve los niveles. |
| `DashboardBuilder` | Texto del dashboard en español (probable y testeable). |
| `ChartProjection` | Dibujo de rangos, niveles, proyecciones y etiquetas, con caché de pinceles y fuentes. |
| `DashboardRenderer` | Dibujo del panel: mide, coloca, pinta, recorta y desplaza con la rueda cuando no cabe en pantalla. |
| `SessionIntelligenceIndicator` | Ajustes (`[Display]`), `OnCalculate`, `OnRender`. Sin lógica de negocio. |

## 5. Decisiones de ingeniería

- **Repintado controlado:** `SessionEngine` guarda una copia del estado anterior a cada
  barra. Si ATAS vuelve a calcular la barra en curso, el estado se restaura y se
  recalcula: no se duplica volumen ni se mueven los rangos ya formados.
- **Sin mirar el futuro:** una sola pasada en orden. Un cálculo histórico da lo mismo
  que el cálculo en vivo del mismo momento.
- **Una DLL:** el proyecto del indicador compila `src/**`. El proyecto de pruebas
  compila solo `src/Core/**` enlazado. Así se distribuye un único archivo y las
  pruebas corren sin ATAS.
- **Nada de valores inventados:** lo que no está implementado aparece como
  `UNDETERMINED` o simplemente no se muestra. No hay placeholders con datos falsos.
- **Formatos fijos:** precios con `0.00` y cultura invariante, para que las columnas
  queden alineadas y las pruebas sean estables.
