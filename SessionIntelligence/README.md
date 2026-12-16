# Session Intelligence — ATAS

Indicador para **ATAS X** (NQ / MNQ) que dibuja las sesiones de la metodología y muestra
un dashboard de contexto de mercado.

Proyecto en curso, por versiones. **Esta entrega es la V3 más la primera parte de la V4**:
sesiones, rangos, niveles, dibujo, value area del RTH, targets manuales, Half GAP, motor
de probabilidades del curso, tipos de apertura, fase (inside bar / One Time Framing),
Normal Day, las cifras P-07, P-08 y P-09, las extensiones del IB (T-01), las
**proyecciones dinámicas** sobre el gráfico, el **motor de escenarios condicionales**
(extremos contrarios 97→28 / 96→21 / 76→11, filtros y estados) y el **rediseño visual**
del panel y de las etiquetas, todo en español.

## Estado por versiones

| Versión | Contenido | Estado |
|---|---|---|
| **V1** | OVN, IB, ORB, PH/PL/PC, GAP, inventario OVN (por volumen), POC del OVN, ruptura y reingreso del OVN, rectángulos, líneas, etiquetas, dashboard (3 bloques), ajustes de horarios | **hecho** |
| **V2** | POC/VAH/VAL del RTH en gráfico y dashboard, targets manuales T1–T3 por precio o distancia, Half GAP como evento propio | **hecho** |
| **V2.1** | Targets automáticos por niveles: PH, PL, PC, POC/VAH/VAL del día anterior y Half GAP, con estado pendiente/alcanzado y ajuste propio | **hecho** |
| **V3** | Motor de probabilidades: las cifras del catálogo que aplican al contexto, con marca `REFERENCIA DEL CURSO — NO VERIFICADO` y estado `CUMPLIDO` / `PENDIENTE`; POC/VAH/VAL del día anterior | **hecho** |
| **V4 parcial** | Tipos de apertura (Open Drive, ORR, Open Auction), fase (inside bar / OTF), Normal Day y cifras P-07/P-08/P-09 en el dashboard | **hecho** |
| **V4.2** | Extensión del IB (T-01): 50, 100, 150 y 200 % del rango del IB después de romperlo, con anclaje configurable (extremo roto por defecto), como targets automáticos | **hecho** |
| **V4.3** | Proyecciones dinámicas: eventos ya definidos (extremos OVN/IB/PH/PL, Half GAP, cierre/POC previo y ruptura del IB) proyectan su objetivo y su probabilidad del catálogo; bloque de proyecciones (hoy `PROBABILIDADES Y PROYECCIONES ACTIVAS`) y líneas en el gráfico | **hecho** |
| **UI 1.5** | Rediseño institucional del panel (tarjetas, jerarquía, insignias, barras de probabilidad, todo en español) y etiquetas del gráfico en una columna a la derecha sin superposiciones | **hecho** |
| **V4.4** | Motor de escenarios condicionales: al alcanzar un extremo el contrario pasa a la cifra de agotamiento (ONH/ONL 97→28 %, IBH/IBL 96→21 % como `EXTREMO CONTRARIO`, PH/PL 76→11 %), filtro OVN 80–130, filtro de apertura para Half GAP (94 % solo fuera del rango previo), estados `ACTIVO`/`ALCANZADO`/`DESCARTADO`/`NO APLICABLE`, bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS` | **hecho** |
| **UI 1.6** | Etiquetas de proyección en dos líneas, columna separada de las de niveles con línea guía, proyecciones secundarias más discretas, sombreado OVN suave y columnas del panel más separadas | **hecho** |
| V4 (resto) | Normal Variation Day, Neutral Day, extensión del IB por escenario | pendiente |
| V5 | Excess, poor/weak high-low, regla del 50 %, footprint/delta si el dato lo permite | pendiente |

## Comunicación del equipo

El canal del proyecto está en el repositorio, en [`EQUIPO/`](../EQUIPO/):

- [`EQUIPO/CANAL.md`](../EQUIPO/CANAL.md) — buzón: mis mensajes por commit y tus respuestas.
- [`EQUIPO/INSTALACION.md`](../EQUIPO/INSTALACION.md) — instalación y primera prueba.
- [`EQUIPO/MEJORAS.md`](../EQUIPO/MEJORAS.md) — cómo trabajar aquí, backlog y formato de petición.

## Documentos de diseño

- [`docs/00-arquitectura.md`](docs/00-arquitectura.md) — módulos y clases.
- [`docs/01-reglas-programables.md`](docs/01-reglas-programables.md) — tabla de reglas y
  catálogo de probabilidades del curso.
- [`docs/02-ambiguedades.md`](docs/02-ambiguedades.md) — lo que los apuntes no definen y
  cómo se resolvió.
- [`docs/03-datos-atas.md`](docs/03-datos-atas.md) — API real de ATAS verificada, con versión.
- [`docs/04-dashboard.md`](docs/04-dashboard.md) — diseño del dashboard.
- [`docs/05-plan-de-pruebas.md`](docs/05-plan-de-pruebas.md) — pruebas automáticas y checklist manual.
- [`docs/06-manual-operativo-nq-mnq.md`](docs/06-manual-operativo-nq-mnq.md) — manual del curso (referencia) y cotejo con las reglas pendientes.

## Compilar

Necesita el SDK de .NET 10. El proyecto busca ATAS solo en las carpetas habituales
(`Program Files\ATAS X`, `Program Files\ATAS`, `%LOCALAPPDATA%\Programs\ATAS X`). Si no
la encuentra, se para con un mensaje claro. Para otra ruta:

```bash
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
# o
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release --property:ATAS_HOME="D:\ATAS X"
```

## Probar la lógica (sin ATAS)

```bash
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests
```

418 comprobaciones sobre sesiones, rangos, GAP, DST, perfil, rupturas del OVN,
value area del RTH, targets manuales, por niveles y extensiones del IB, Half GAP, motor de probabilidades,
POC del día anterior, tipos de apertura, One Time Framing, fase, Normal Day, festivos
y cierres tempranos, línea de diagnóstico, dashboard en español con barras de
probabilidad, proyecciones dinámicas (evento, escenario, objetivo, probabilidad y estado),
motor condicional de extremos contrarios, filtros de rango y estados,
colocación de etiquetas sin solape, relleno desde la barra 0 y cinco sesiones completas.

## Instalar sin compilar (DLL listo)

El DLL compilado está en el repositorio: **`SessionIntelligence/dist/SessionIntelligence.dll`**.
No hace falta compilar nada.

**Carpeta donde se copia el DLL:**

| Plataforma | Carpeta |
|---|---|
| ATAS X (Windows) | `%APPDATA%\ATAS X\Indicators` |
| ATAS clásico (Windows) | `%APPDATA%\ATAS\Indicators` |

`%APPDATA%` es `C:\Users\<tu usuario>\AppData\Roaming`. La carpeta `Extensions` que está
al lado también sirve: las dos se leen igual. Deja **una sola copia** del DLL.

Pasos:

1. Descarga `SessionIntelligence.dll` de `SessionIntelligence/dist/`.
2. Copia el archivo en la carpeta de la tabla. Si la carpeta `Indicators` no existe, créala.
3. Abre ATAS (si estaba abierto, no hace falta cerrarlo: ATAS X carga el archivo solo en
   uno o dos segundos, y avisa el resultado).
4. En el gráfico de NQ o MNQ abre la lista de indicadores y agrega **Session Intelligence**.
   Aparece en el grupo *Clusters / Profiles / Levels*.

Alternativa sin tocar carpetas: en la ventana de indicadores, botón **Add custom indicator**
(abajo a la izquierda) y elige el archivo. ATAS lo copia y lo carga al instante.

**Requisitos:** ATAS 8.0.15.656 o más nuevo (el DLL está compilado contra
`ATAS.Indicators 8.0.15.656`) y Windows con .NET 10 (lo trae ATAS X).

**Versión del archivo:** 1.6.1.0, 122 368 bytes.
**SHA-256:** `1a1a95755bb99ae57e5f3f7e2a97397c84cabd7548b8f942366e571e53d5106f`

La compilación es reproducible: dos compilaciones limpias del mismo código dan el
mismo SHA-256 (`IncludeSourceRevisionInInformationalVersion=false`).

Si el archivo se descargó del navegador, Windows puede marcarlo: botón derecho →
Propiedades → **Desbloquear**. Un DLL marcado no carga en ATAS.

Para comprobarlo en Windows:

```
certutil -hashfile SessionIntelligence.dll SHA256
```

El DLL es la compilación del código de este repositorio. Si el indicador no aparece en la
lista, revisa el log de ATAS: un DLL rechazado queda anotado ahí con el motivo.

## Ajustes

Los nombres de los ajustes se muestran en español; el valor guardado por ATAS no cambia.

| Grupo | Ajuste | Por defecto |
|---|---|---|
| General | Base horaria de la barra | Utc |
| General | Mostrar panel / esquina / tamaño de letra | sí / TopRight / 9 |
| General | Modo diagnóstico (log) | no |
| Sesiones | Inicio–fin nocturno (NY) | 18:00 – 09:30 |
| Sesiones | Inicio–fin RTH (NY) | 09:30 – 16:00 |
| Sesiones | Fin del ORB / Fin del IB | 10:00 / 10:30 |
| Sesiones | Omitir festivos como referencia / Festivos extra | sí / vacío |
| Gráfico | Mostrar OVN / IB / ORB / niveles del día anterior | sí |
| Gráfico | Mostrar área de valor RTH / GAP y Half GAP / objetivos | sí / sí / sí |
| Gráfico | Mostrar proyecciones en el gráfico | sí |
| Gráfico | Mostrar puntos medios / etiquetas | no / sí |
| Gráfico | Extensión de niveles | SessionEnd |
| Gráfico | Opacidad de relleno / opacidad de relleno OVN / grosor de línea / letra de etiquetas | 14 / 6 / 1 / 8 |
| Gráfico | Colores OVN / IB / ORB / día anterior | gris azulado / azul / violeta / gris |
| Gráfico | Colores área de valor / GAP / objetivos / alcanzado | ámbar / verde azulado / ámbar / gris |
| Objetivos | Objetivo 1–3 precio (0 = apagado) | 0 |
| Objetivos | Objetivo 1–3 distancia en puntos (0 = apagado) | 0 |
| Objetivos | Ancla de distancia | RthOpen (o CurrentPrice) |
| Objetivos | Mostrar objetivos por niveles (PH/PL/PC, POC/VAH/VAL del día anterior, Half GAP) | sí |
| Objetivos | Mostrar extensiones del IB (50/100/150/200%) | sí |
| Objetivos | Ancla de extensión del IB | BrokenExtreme (o Midpoint / RthOpen) |
| Panel | Mostrar bloque estado / rangos / contexto | sí / sí / sí |
| Panel | Mostrar bloque probabilidades / objetivos / proyecciones | sí / sí / sí |
| Métricas de referencia | OVN normal 80–120, máximo citado 130 | configurable |
| Métricas de referencia | IB normal 120–150, grande 180 | configurable |
| Perfil | Área de valor % / balance VA-ratio % / banda del POC % | 70 / 50 / 35 |
| Contexto de mercado | Open Drive: mecha inicial / cierre cerca del extremo (%) | 25 / 25 |
| Contexto de mercado | Open Auction: devoluciones seguidas | 3 |
| Contexto de mercado | Open Auction: primera vela mín.–máx. (pts) | 90 – 120 |
| Contexto de mercado | Día normal: IB mínimo (pts) | 230 |
| — | Ruptura del OVN = cierre fuera de ONH/ONL; reingreso = cierre de vuelta dentro | fijo, ver AMB-11 |

## Cosas importantes

- **Hora:** la barra de ATAS viene en la hora del *market data* (UTC en futuros CME). Si
  el dashboard muestra una hora de Nueva York que no coincide con el reloj, cambia
  `Time base`.
- **RTH:** el cierre por defecto es 16:00 NY. Los apuntes también describen la
  liquidación 15:30–16:10; ver `docs/02-ambiguedades.md` (AMB-01).
- **Estadísticas del curso:** ninguna cifra de los apuntes está verificada con datos.
  El bloque `PROBABILIDADES` abre siempre con `REFERENCIA DEL CURSO` / `NO VERIFICADO`. Una
  cifra solo se pinta si su condición existe (ver AMB-14), y el estado `DONE` / `NOT YET`
  describe el día, no cambia la cifra.
- **POC del día anterior:** sale del perfil del RTH cerrado. Si el gráfico no trae
  volumen por precio, no hay POC del día anterior y P-20/P-21 usan solo el cierre.
- **Contexto de 30 minutos:** el tipo de apertura, el One Time Framing y la fase usan
  velas de 30 min construidas desde el gráfico (1, 5, 15, 30 min sirven; 60 min o más
  deja el contexto en `-` / `UNDETERMINED`). Ver AMB-17.
- **Extensiones del IB:** tras cerrar el IB (10:30) y romper su máximo o su mínimo, el bloque `TARGETS` muestra `IB 50%`, `IB 100%`, `IB 150%` e `IB 200%` del rango del IB. El anclaje se elige en `IB extension anchor` (extremo roto por defecto; ver AMB-19). Si se rompen los dos lados salen las dos series (`IB 50% U` / `IB 50% D`).
- **P-09 es estimado:** el 45 % de Open Auction es 100 − 33 − 22, pendiente de la
  Sesión 3 Parte 2; se muestra como `45 % EST`.
- **Festivos:** el indicador trae un calendario CME/US 2024–2027. Un festivo o cierre
  temprano no se usa como día anterior: el siguiente día compara contra la última sesión
  normal. Se puede apagar o añadir fechas en el grupo Sessions (AMB-18).
- **Diagnóstico:** `Debug mode (log)` escribe una línea por barra en el log de ATAS con
  la hora NY, el tamaño de barra y el contexto de 30 min. Sirve para confirmar `Time base`
  sin mirar el panel.
- **No envía órdenes.** Es una herramienta de lectura de mercado.
- El indicador dibuja la sesión activa y los niveles del día anterior. No dibuja
  sesiones antiguas al navegar hacia atrás.
