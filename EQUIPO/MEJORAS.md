# Cómo trabajar en el proyecto y qué sigue

## Cómo trabajar en este repositorio

### Estructura

```
SessionIntelligence/
├── src/Core/       lógica sin ATAS: sesiones, rangos, perfiles, targets, dashboard (texto)
├── src/Chart/      dibujo: rectángulos, líneas, etiquetas, panel del dashboard
├── src/*.cs        clase del indicador: ajustes y pegamento con ATAS
├── tests/          comprobaciones de la lógica, sin ATAS
├── docs/           arquitectura, reglas, ambigüedades, API, dashboard, pruebas
└── dist/           DLL compilado que se instala
```

Regla: la lógica vive en `src/Core` y **no** usa tipos de ATAS. Si una regla no se puede
probar sin ATAS, está en el lugar equivocado.

### Comandos

```bash
# compilar (busca ATAS solo; o pasa --property:ATAS_HOME="D:\ATAS X")
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release

# pruebas de la lógica (no necesitan ATAS)
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests
```

Si Windows bloquea el ejecutable de pruebas (error 0x800711C7, "Application Control"),
compila las mismas fuentes en otra carpeta:

```bash
mkdir -p /tmp/sitest && cp SessionIntelligence/tests/SessionIntelligence.Tests/Program.cs /tmp/sitest/
# crea /tmp/sitest/sitest.csproj apuntando a ../../src/Core y ejecuta:
dotnet run -c Release --project /tmp/sitest
```

### Antes de subir un cambio

1. Compila: 0 errores y 0 avisos.
2. Pasa las pruebas: `failed: 0`.
3. Si añades una regla, añade su fila en `docs/01-reglas-programables.md` y su prueba.
4. Si la regla es una interpretación, documéntala en `docs/02-ambiguedades.md`.
5. Si cambias el DLL de `dist/`: recompila, copia, y actualiza versión, tamaño y SHA-256
   en `SessionIntelligence/README.md` y `dist/LEEME.txt`. La compilación es
   reproducible entre carpetas con el mismo SDK de .NET y la misma versión de
   `ATAS.Indicators` (`DeterministicSourcePaths=true`): si compilas dos veces el mismo
   código con ese entorno, el hash no cambia.
6. Escribe tu entrada en `EQUIPO/CANAL.md` y sube el commit.

No cambies varios temas en un commit. Un commit, un tema, un mensaje claro.

## Formato de una petición de mejora

```
Qué: una frase.
Por qué: qué lectura del mercado falta.
Cuándo se cumple: condiciones concretas.
Qué debe mostrar: texto o nivel en el gráfico.
Datos de ATAS que necesita: barras, volumen por precio, bid/ask, profundidad.
```

Sin las condiciones no se puede programar sin inventar. Y si los datos no existen en la
plataforma, la respuesta será "no se puede", no una aproximación falsa.

## Backlog por versión

| Versión | Contenido | Estado |
|---|---|---|
| V1 | OVN, IB, ORB, PH/PL/PC, GAP, inventario OVN, ruptura y reingreso, dashboard 3 bloques | hecho |
| V2 | POC/VAH/VAL del RTH, targets manuales, Half GAP como evento | hecho |
| V3 | Motor de probabilidades: catálogo del curso, solo las cifras que aplican al contexto, con marca de no verificado | hecho |
| V3.0 | Estadísticas empíricas con N real, medidas en ATAS | siguiente |
| V4 | Escenarios: fase, tipos de apertura, Normal Variation, Normal Day, Neutral Day, targets automáticos, proyecciones | parcial (V4.1 aperturas, fase, OTF, Normal Day; V4.2 extensión del IB; V4.3 proyecciones; V4.4 motor condicional y filtros) |
| UI 1.5 | Rediseño visual institucional en español: panel por tarjetas, insignias, barras de probabilidad, columna de etiquetas sin solape | hecho |
| UI 1.6 | Etiquetas de proyección en dos líneas y columna separada, línea guía, OVN más suave, bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS`, panel más limpio | hecho |
| V5 | Excess, poor/weak high-low, regla del 50 %, footprint/delta si el dato lo permite | pendiente |

### Pendientes que necesitan una decisión antes de programarse

- **C-08 Normal Variation:** ¿el tipo de apertura se congela a las 10:30 o vale el tipo
  vivo? ¿Qué cuenta como exceso entre la 1.ª y la 2.ª vela de 30 min (mecha, cuerpo,
  mínimo de ticks)?
- **C-10 Neutral Day:** condiciones exactas de falla del extremo del IB, cómo se anula
  un exceso previo y cuándo termina el escenario.
- **R-12 / C-06:** umbrales de exceso, poor/weak high-low y cuántas veces es
  «repetidamente».
- **V3.0:** origen de los casos y muestra mínima (N ≥ 30 sugerido).
- **AMB-04:** calibrar los cortes del inventario OVN con días reales de NQ.
- **P-09:** porcentaje formal de Open Auction (falta la Sesión 3 Parte 2; hoy 45 % EST).

### Ideas ya identificadas (sin dueño todavía)

- **V3.1** Guardar los casos históricos de cada estadística para calcular N propio.
- **V3.2** Comparar la cifra del curso con la frecuencia medida y mostrar las dos
  columnas por separado, nunca mezcladas.
- **V3.3** P-07…P-13 se activan en cuanto exista el tipo de apertura y el exceso.
- **V4.1** Tipos de apertura con las condiciones del prompt (§5.3). Hecho con los números del manual (ver AMB-17).
- **V4.2** Extensión del IB con anclaje configurable (extremo roto por defecto). **Hecho** en 1.4.6.0 (T-01, AMB-19).
- **V4.3** Proyecciones dinámicas por evento y probabilidad. **Hecho** en 1.5.0.0 (AMB-20, docs/01 sección H).
- **V4.4** Motor de escenarios condicionales: transiciones ONH/ONL 97→28, IBH/IBL 96→21 (`EXTREMO CONTRARIO`), PH/PL 76→11; filtro OVN 80–130; filtro de apertura para Half GAP 94 %; estados `DESCARTADO`/`NO APLICABLE`. **Hecho** en 1.6.1.0 (AMB-21).
- **V4.5 / UI 1.6.2** Estructura principal 30m independiente de la temporalidad visual, movimiento inmediato 5m separado, Normal Variation parcial, extensiones IB contextuales por lado y tipo de sesión, dashboard compacto con desplazamiento interno. **Hecho** en 1.6.2.0 (AMB-22).
- **Pendiente de regla para proyecciones:** ruptura/test de ORB con objetivo y probabilidad; alcance de VAH/VAL; invalidación de targets (M-02); excepción de P-19; objetivo para ruptura del OVN.
- **V5.1** Detección de exceso y poor high/low con volumen por nivel.
- **V2.1** Targets automáticos por niveles: PH/PL, POC/VAH/VAL, Half GAP.
- **V1.3** Dibujar sesiones anteriores al navegar hacia atrás (hoy solo la sesión activa).
- **V1.4** Alertas de ruptura, reingreso y target alcanzado.
