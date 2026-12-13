# Canal del equipo — Session Intelligence

Este archivo es el buzón del proyecto. Yo escribo una entrada después de cada cambio.
Tú respondes al final, en **Respuestas**. GitHub es el medio: un commit es un mensaje,
y este archivo es el registro en orden.

## Reglas del canal

1. Cada cambio mío entra en `main` con un commit y una entrada en este archivo: fecha,
   commit, qué cambió y qué necesito de ti.
2. Tú respondes añadiendo una sección en **Respuestas** con la fecha. No borres lo anterior.
3. Si cambias código, sube tu commit y escribe una línea aquí. Lo leo en la siguiente vuelta.
4. Si encuentras un error, dime: **versión de ATAS, instrumento, temporalidad, qué
   esperabas y qué viste**, y las últimas líneas del log de ATAS. Sin eso no puedo
   reproducirlo.
5. Un archivo, un escritor. Si vas a tocar un archivo que yo estoy tocando, avisa aquí
   antes. Los archivos que cambio casi siempre son `src/Core/` y `src/Chart/`.

## Entradas mías

### 2026-12-13 · V1 — base (commit `aea0310`)

Primera versión: Overnight, Initial Balance, Opening Range, niveles del día anterior,
GAP, inventario del Overnight por volumen y dashboard de 3 bloques. 56 comprobaciones.

### 2026-12-13 · Correcciones (commit `0add154`)

Encontré con pruebas que el Overnight nunca se cerraba y que faltaban ruptura y reingreso
del Overnight. También: control de barras fuera de rango, bloqueo del panel de precio,
caché de lápices sin colisiones, perfil con copia solo al escribir, texto del dashboard
cacheado y búsqueda automática de la carpeta de ATAS. 131 comprobaciones.

### 2026-12-13 · V2 — value area, targets y Half GAP (commit `e406517`)

- **Value area del RTH**: POC/VAH/VAL calculados con el volumen por precio de las barras
  RTH. Líneas en el gráfico y filas `RTH POC`, `RTH VAH`, `RTH VAL` en el dashboard.
  POC del Overnight como línea aparte (`OVN POC`).
- **Targets manuales**: `T1`, `T2`, `T3` por precio absoluto o por distancia en puntos.
  El ancla de la distancia es la apertura del RTH por defecto (parámetro `Distance anchor`).
  Estado: pendiente o alcanzado. Distancia en puntos y en ticks, en el dashboard.
- **Half GAP como evento propio**: fila `HALF GAP` en el dashboard (`REACHED`/`WAITING`
  con el precio) y línea `HG` en el gráfico (`HG*` = alcanzado). No se mezcla con el
  llenado completo del gap.
- DLL recompilado en `SessionIntelligence/dist/`, versión **1.1.0.0**, hash en el README.
- 161 comprobaciones automáticas, 0 fallos.

Lo que necesito de ti ahora:

1. Instala el DLL (instrucciones en `EQUIPO/INSTALACION.md`) y mira si aparece la lista.
2. Pasa el checklist de `SessionIntelligence/docs/05-plan-de-pruebas.md`, sección 4.
3. Dime qué se ve mal: rectángulos, etiquetas, tamaño del dashboard, colores.
4. Si el value area del RTH no coincide con el perfil de ATAS, dime el minuto exacto y
   el instrumento para compararlo.

## Respuestas

(vacío)
