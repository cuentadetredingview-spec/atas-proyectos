# Session Intelligence — ATAS

Indicador para **ATAS X** (NQ / MNQ) que dibuja las sesiones de la metodología y muestra
un dashboard de contexto de mercado.

Proyecto en curso, por versiones. **Esta entrega es la V3 más la primera parte de la V4**:
sesiones, rangos, niveles, dibujo, value area del RTH, targets manuales, Half GAP, motor
de probabilidades del curso, tipos de apertura, fase (inside bar / One Time Framing),
Normal Day y las cifras P-07, P-08 y P-09.

## Estado por versiones

| Versión | Contenido | Estado |
|---|---|---|
| **V1** | OVN, IB, ORB, PH/PL/PC, GAP, inventario OVN (por volumen), POC del OVN, ruptura y reingreso del OVN, rectángulos, líneas, etiquetas, dashboard (3 bloques), ajustes de horarios | **hecho** |
| **V2** | POC/VAH/VAL del RTH en gráfico y dashboard, targets manuales T1–T3 por precio o distancia, Half GAP como evento propio | **hecho** |
| **V2.1** | Targets automáticos por niveles: PH, PL, PC, POC/VAH/VAL del día anterior y Half GAP, con estado pendiente/alcanzado y ajuste propio | **hecho** |
| **V3** | Motor de probabilidades: las cifras del catálogo que aplican al contexto, con marca `COURSE REFERENCE — NOT VERIFIED` y estado `DONE` / `NOT YET`; POC/VAH/VAL del día anterior | **hecho** |
| **V4 parcial** | Tipos de apertura (Open Drive, ORR, Open Auction), fase (inside bar / OTF), Normal Day y cifras P-07/P-08/P-09 en el dashboard | **hecho** |
| **V4.2** | Extensión del IB (T-01): 50, 100, 150 y 200 % del rango del IB después de romperlo, con anclaje configurable (extremo roto por defecto), como targets automáticos | **hecho** |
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

313 comprobaciones sobre sesiones, rangos, GAP, DST, perfil, rupturas del OVN,
value area del RTH, targets manuales, por niveles y extensiones del IB, Half GAP, motor de probabilidades,
POC del día anterior, tipos de apertura, One Time Framing, fase, Normal Day, festivos
y cierres tempranos, línea de diagnóstico, dashboard, relleno desde la barra 0 y cinco
sesiones completas.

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

**Versión del archivo:** 1.4.6.0, 94 208 bytes.
**SHA-256:** `df1f1e371dc13ab8468435703d361c6185850abf35489098489f40b8915082d2`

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

| Grupo | Ajuste | Por defecto |
|---|---|---|
| General | Time base of bar time | Utc |
| General | Show dashboard / corner / font size | sí / TopRight / 8,5 |
| General | Debug mode (log) | no |
| Sessions | Overnight start–end (NY) | 18:00 – 09:30 |
| Sessions | RTH start–end (NY) | 09:30 – 16:00 |
| Sessions | Opening range end / Initial balance end | 10:00 / 10:30 |
| Chart display | Show OVN / IB / ORB / previous levels | sí |
| Chart display | Show midpoints / labels | no / sí |
| Chart display | Level extension | SessionEnd |
| Chart display | Fill opacity / line width / label font size | 18 / 1 / 7,5 |
| Chart display | Colors OVN / IB / ORB / previous | gris azul / azul / morado / gris |
| Dashboard | Show status / ranges / context block | sí / sí / sí |
| Chart display | Show RTH value area / gap / targets | sí / sí / sí |
| Chart display | Value area / gap / target / target reached color | ámbar / verde azulado / ámbar / verde gris |
| Targets | Target 1–3 price (0 = off) | 0 |
| Targets | Target 1–3 distance in points (0 = off) | 0 |
| Targets | Distance anchor | RthOpen (o CurrentPrice) |
| Targets | Show level targets (PH/PL/PC, POC/VAH/VAL del día anterior, Half GAP) | sí |
| Targets | Show IB extensions (50/100/150/200%) | sí |
| Targets | IB extension anchor | BrokenExtreme (o Midpoint / RthOpen) |
| Dashboard | Show targets block | sí |
| Dashboard | Show probabilities block | sí |
| Reference metrics | OVN normal 80–120, máximo citado 130 | configurable |
| Behavioral notes | Ruptura del OVN = cierre fuera de ONH/ONL; reingreso = cierre de vuelta dentro | fijo, ver AMB-11 |
| Reference metrics | IB normal 120–150, grande 180 | configurable |
| Profile | Value area % / balance VA-ratio % / POC band % | 70 / 50 / 35 |
| Market context | Open Drive max first wick / close near extreme (%) | 25 / 25 |
| Market context | Open Auction: returns in a row | 3 |
| Market context | Open Auction: first candle min–max (pts) | 90 – 120 |
| Market context | Normal Day: IB min (pts) | 230 |
| Sessions | Skip holiday sessions as reference | sí |
| Sessions | Extra holiday dates (yyyy-MM-dd, comma) | vacío |

## Cosas importantes

- **Hora:** la barra de ATAS viene en la hora del *market data* (UTC en futuros CME). Si
  el dashboard muestra una hora de Nueva York que no coincide con el reloj, cambia
  `Time base`.
- **RTH:** el cierre por defecto es 16:00 NY. Los apuntes también describen la
  liquidación 15:30–16:10; ver `docs/02-ambiguedades.md` (AMB-01).
- **Estadísticas del curso:** ninguna cifra de los apuntes está verificada con datos.
  El bloque `PROBABILITIES` abre siempre con `COURSE REFERENCE` / `NOT VERIFIED`. Una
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
