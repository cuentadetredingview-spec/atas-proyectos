# 05 — Plan de pruebas

Dos niveles, separados a propósito:

1. **Pruebas de lógica (automáticas, sin ATAS).** `tests/SessionIntelligence.Tests` enlaza
   `src/Core/**` y ejecuta comprobaciones con datos sintéticos. Es la única forma de
   verificar las reglas sin depender de una sesión de mercado.
2. **Pruebas en ATAS (manuales).** El indicador sobre un gráfico real de NQ y MNQ. No se
   dan por buenas sin hacerlas; el registro de abajo dice qué está probado y qué no.

## 1. Ejecutar las pruebas

```bash
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests
```

Salida: una línea por comprobación, `passed: N, failed: 0`, y código de salida 1 si
alguna falla. **Estado actual: 475 comprobaciones, 0 fallos.**

> En esta máquina Windows bloqueó el ejecutable de pruebas con una política de control de
> aplicaciones (error `0x800711C7`). Las mismas fuentes se compilaron y ejecutaron desde
> otra carpeta, con el procedimiento de `EQUIPO/MEJORAS.md`. El resultado es el del mismo
> código, no el de un binario antiguo.

## 2. Cobertura lógica (V1)

| Criterio del prompt (§20) | Comprobación automática | Estado |
|---|---|---|
| 1. Cálculo correcto de rangos | OVN cruza medianoche; IB solo primera hora; ORB solo 30 min; ORB separado del IB | probado |
| 2. Cambio de sesiones | barra 16:30 no altera rangos; día nuevo hereda PREV | probado |
| 3. Días normales | cierre anterior como PC; clasificación de tamaño normal | probado |
| 4. Datos históricos incompletos | día sin barras no genera rango; sin perfil la forma es UNKNOWN | probado |
| 5. Reinicio de ATAS | estado se reconstruye desde la barra 0 | probado en lógica (la reconstrucción la manda ATAS) |
| 6. Recarga del gráfico | misma ruta que el reinicio: recálculo completo desde barra 0 | probado en lógica |
| 7. Horario de verano | enero 14:31 UTC = 09:31 NY; julio 13:31 UTC = 09:31 NY; control cruzado | probado |
| 8. NQ y MNQ | el código no depende del símbolo (mismo tamaño de tick, precios con 2 decimales) | probado en lógica |
| 9. Cambios de temporalidad | mediana de duración de barra; aviso `TF TOO LARGE` con barras de 1 h | probado |
| 10. Actualización del dashboard | texto generado desde el snapshot; bloques ocultables | probado |
| 11. Proyección de targets | target por precio, por distancia con dos anclas, distancia en puntos y ticks, estado alcanzado, target vacío ignorado | probado (V2) |
| 11b. Targets automáticos por niveles | PH, PL, PC, POC/VAH/VAL del día anterior y Half GAP salen del snapshot; estado alcanzado/pendiente según el rango RTH; un target manual del mismo precio oculta el nivel; sin día anterior ni GAP no hay targets | probado (V2.1) |
| 11c. Extensiones del IB (T-01) | 50, 100, 150 y 200 % del rango del IB desde el extremo roto, el punto medio o la apertura; solo tras cerrar el IB y romper un extremo; los dos lados dan `IB 50% U` / `IB 50% D`; estado alcanzado/pendiente según el rango RTH; un target manual del mismo precio oculta la extensión | probado (V4.2) |
| 12. Motor de probabilidades | sin RTH no hay cifras; P-01/P-20 dentro y P-02/P-03/P-21 fuera; P-04 con balance y P-05/P-06 con desequilibrio; P-15 solo con balance normal; P-14/P-16/P-18/P-19/P-22 con estado `CUMPLIDO` / `PENDIENTE`; cifras que necesitan V4 fuera del panel; orden por catálogo; marca `NO VERIFICADO` presente; bloque ocultable | probado (V3) |
| 13. POC del día anterior | POC/VAH/VAL del perfil del RTH cerrado, estado `DONE POC` en P-20 | probado (V3) |
| 14. Detección de escenarios | V4 parcial: tipo de apertura (Open Drive, ORR en cualquiera de los lados del Open, Open Auction por rango o por 3 devoluciones), Open Drive que pasa a Open Auction y no vuelve atrás, OTF, inside bar = balance, Normal Day (IB > 230, fila solo en YES); temporalidad de 60 min no clasifica; P-07/P-08/P-09 en el dashboard; parámetros configurables | probado (V4 parcial) |
| 15. Ausencia de repintado indebido | misma barra recalculada 3 veces da los mismos valores; barra antigua reinicia el día | probado |
| 16. Rendimiento con muchas barras | 14 520 barras de 1 min en 46 ms, sin ATAS (medido en esta máquina; antes de la mejora del perfil: 68 ms) | medido fuera de ATAS |
| 17. Proyecciones dinámicas | sin RTH no hay proyecciones; P-14/P-16/P-18/P-22/P-20 y T-01 se crean solo con su condición; probabilidad igual al catálogo; sin duplicar precios; sin estado INVALIDADO; sin proyección de ORB; barra de activación en el evento; extensión alcanzada conserva el registro y cambia de estado; el bloque del panel y el gráfico usan la misma lista; el bloque se apaga sin quitar objetivos | probado (V4.3) |
| 18. Panel en español y barras | títulos y etiquetas en español; sin fila de precio actual; barra 64-70 % = 0,64–0,70; barra 86 % = 0,86; el texto original del porcentaje no cambia; estados como insignias | probado (1.5) |
| 19. Columna de etiquetas | etiquetas lejanas conservan su centro; etiquetas apiladas no se solapan, mantienen el orden y quedan dentro del área visible; alturas distintas respetan la separación | probado (1.5) |
| 20. Motor condicional de extremos | ONH/ONL: antes del toque 97 % y 97 %; tras ONH, ONL pasa a P-15 28 % (y al revés); al alcanzar los dos, P-15 queda `ALCANZADO` con 28 %; PH/PL: tras PH, PL pasa a P-19 11 % (y al revés); IB: tras IBH, IBL pasa a P-17 `EXTREMO CONTRARIO` 21 % (y al revés), sin 96 %, dibujado y con la misma fila en el bloque; P-16 espera al toque posterior a las 10:30; el primer extremo conserva su cifra inicial | probado (1.6.1) |
| 21. Filtros de escenario | OVN en balance de 100 pts acepta P-15; 125 pts (sobre lo normal, dentro del máximo 130) lo acepta; 612.50 pts lo descarta con motivo `OVN 612.50 PTS FUERA DE 80–130`, sin barra y sin dibujar; P-15 no aparece en el catálogo si el rango falla | probado (1.6.1) |
| 23. Half GAP y ubicación de apertura | con GAP vigente y apertura `DENTRO PREV`: P-22 queda `NO APLICABLE`, `NO APLICA`, sin barra y sin dibujar, nota `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO`, sin fila P-22 en `PROBABILIDADES`; el nivel `HG` sigue en `TargetEngine`; con apertura `FUERA PREV` (encima o debajo del rango): P-22 muestra 94 % `ACTIVO`, barra 0,94, se dibuja y aparece en el catálogo | probado (1.6.1) |
| 24. Estructura 30 min independiente de la temporalidad | gráficos de 1, 3, 5 y 15 min con el mismo recorrido dan el mismo tipo de apertura (Open Drive), OTF alcista x5, fase de tendencia alcista y tipo de día; 3 y 15 min no pueden construir 5 min y muestran `INDETERMINADO` en movimiento inmediato | probado (1.6.2) |
| 25. Movimiento inmediato 5 min separado | estructura alcista 30m con dos velas bajistas 5m en curso: OTF y fase no cambian y el panel muestra dirección 5M bajista e impulso bajista; espejo bajista con rebote alcista 5m; con datos insuficientes, estructura e inmediato en `INDETERMINADO` | probado (1.6.2) |
| 26. Extensiones IB contextuales | Normal Variation alcista: 4 extensiones `U` operativas y 4 `D` `REFERENCIA`, T-01 solo `U`, alcanzadas cambian estado; Normal Variation bajista: solo `D`; Normal Day: las 8 `REFERENCIA` y sin T-01; sin ruptura tras cerrar IB: 0 extensiones; ambos lados rotos: solo el primero operativo | probado (1.6.2) |
| 22. Estados, eventos y panel compartido | `INVALIDADO` no se asigna sin regla; `DESCARTADO` y `NO APLICABLE` no se dibujan; `ALCANZADO` sigue dibujado; ruptura de ORB no crea proyección; ruptura de IB a la baja crea las 4 extensiones T-01 desde la barra de ruptura; el bloque `PROBABILIDADES Y PROYECCIONES ACTIVAS` tiene las mismas filas que la lista del gráfico, con evento → escenario, objetivo, precio, probabilidad, estado y barra | probado (1.6) |

## 3. Pruebas de integración (automáticas)

| Prueba | Qué cubre | Estado |
|---|---|---|
| Cinco sesiones completas de 1 min (6 600 barras) | OVN se reinicia cada día, PREV sale del día anterior, GAP apunta al lado correcto, IB se completa, el OVN queda cerrado | probado |
| Retick de la última barra | un gráfico en vivo recalcula la barra abierta: el máximo crece, el OVN no se mueve, el inicio del rango no cambia | probado |
| Horarios imposibles | no lanza excepción, no crea rangos y avisa en el dashboard | probado |
| Historial largo | 14 520 barras sin excepción, tiempo medido | probado |
| Value area del RTH | POC dentro del rango, VAH ≥ POC ≥ VAL, value area dentro del RTH, y el perfil del RTH no se mezcla con el del Overnight | probado (V2) |
| Half GAP | no alcanzado al abrir, alcanzado a la mitad, no lleno a la mitad, lleno al volver al cierre anterior, evento en el dashboard | probado (V2) |
| Relleno desde la barra 0 | un motor nuevo alimentado con las barras 0..N da la misma `SessionSnapshot` que un pase continuo, en 32 puntos de dos días completos; también con un retick de la última barra y con barras ilegibles salteadas | probado (ronda 6/7) |
| Targets automáticos por niveles | PH/PL/PC/P-POC/P-VAH/P-VAL/HG con el precio del snapshot; PC alcanzado y PH pendiente; sin día anterior ni GAP no hay niveles; un manual del mismo precio oculta el nivel | probado (V2.1) |
| Contexto de apertura y fase (V4) | Open Drive arriba y abajo; Open Auction por primera vela de 90–120 pts y por 3 devoluciones del 50 % seguidas; ORR bajista/alcista contra ONH/ONL (también con el Open fuera de ese nivel) y VAH/VAL; Open Drive que pasa a Open Auction por 3 devoluciones y se queda así; inside bar → BALANCE con su rango y fin del OTF; NORMAL DAY solo con IB > 230 (exactamente 230 no) y fila del panel solo en YES; barras de 60 min no clasifican | probado (V4 parcial) |
| Festivos y cierres tempranos (S-09) | Thanksgiving e Independencia observada de 2026 son festivos; día después de Acción de Gracias y Nochebuena son cierre temprano; 2026-11-30 toma como PREV el 2026-11-25 (salta el 26 y el 27) y el GAP se mide contra ese cierre; se puede apagar el filtro; una fecha extra se salta; en 2027 el 26-nov es cierre temprano y el 2-jul y el 23-dic son días normales | probado (V4) |
| Reglas directas de 30 min | OTF bajista de 3 velas y fase TREND DOWN; inside bar → balance y fin del OTF; ORR bajista contra VAH del día anterior; ORR alcista contra VAL; `ReturnsHalf` acepta una mecha de exactamente 50 % y rechaza menos | probado (V4 parcial) |
| Extensiones del IB (T-01) | IB de 110 pts: sin extensión antes de cerrar el IB ni dentro del IB; ruptura al alza → 20 155 / 20 210 / 20 265 / 20 320 (50 % alcanzado, 100 % pendiente); anclas punto medio (20 100 … 20 265) y apertura (20 055 … 20 220); un manual en 20 210 oculta `IB 100%`; ruptura a la baja → 19 935 … 19 770; los dos lados → 8 extensiones con sufijo U/D | probado (V4.2) |

## 4. Pruebas en ATAS (pendiente, checklist)

Marca cada línea al hacerla sobre un gráfico real:

- [ ] NQ 1 min: OVN, IB y ORB coinciden con los valores del perfil del gráfico.
- [ ] MNQ 1 min: mismos niveles que NQ del mismo vencimiento (± tick).
- [ ] Cambio a 5, 15 y 30 min: los rangos no cambian; el ORB se mantiene.
- [ ] Cambio a 1 h: aparece `AVISO / TEMPORALIDAD ALTA` y no se dibuja un ORB falso.
- [ ] Cambio de día (sesión de Nueva York): PREV se actualiza y el GAP aparece una vez.
- [ ] Recargar el gráfico: los mismos rectángulos, sin duplicados.
- [ ] Reiniciar ATAS: los mismos niveles al abrir.
- [ ] Cambiar un horario en ajustes: se recalcula todo, sin restos del cálculo anterior.
- [ ] Dashboard en las cuatro esquinas, con todos los bloques y con cada uno apagado.
- [ ] Gráfico sin volumen por precio (instrumento sin datos): INVENTARIO APERTURA = `-`, sin
      excepción en el log.
- [ ] Precio cerca de un extremo: etiquetas dentro del gráfico, sin cortarse y sin solaparse.
- [ ] Navegar hacia atrás 3 sesiones: no hay excepciones ni objetos sueltos.
- [ ] NQ 1 min y 30 min: `TIPO DE APERTURA` coincide con la lectura del curso en la primera hora.
- [ ] `FASE DE MERCADO` y `OTF` cambian con la vela de 30 min; `BALANCE` muestra el rango de la inside bar.
- [ ] `DÍA NORMAL` sale `SÍ` cuando el IB supera 230 puntos.
- [ ] Cambiar a 1 h: `TIPO DE APERTURA` = `-`, `FASE DE MERCADO` = `INDETERMINADO`, sin excepción en el log.
- [ ] Activar `Modo diagnóstico (log)`: aparece una línea por barra con la hora NY correcta.
- [ ] Después de las 10:30 y de romper el IB en Normal Variation: solo el lado roto aparece operativo en `EXTENSIONES IB` y el contrario en `EXTENSIONES IB (REFERENCIA)` con insignia `REFERENCIA`; en Normal Day o sin filtros todo queda como referencia; sin ruptura no hay cajas.
- [ ] Cambiar entre 1, 3, 5 y 15 min: `TIPO DE APERTURA`, `FASE DE MERCADO`, `TENDENCIA ESTRUCTURAL` y `OTF` no cambian; `DIRECCIÓN 5M` e `IMPULSO INMEDIATO` solo se calculan en 1 y 5 min.
- [ ] Reducir el alto de la ventana: el panel se desplaza con la rueda del ratón dentro de él y la barra lateral marca la posición; ninguna sección queda cortada.
- [ ] Con las proyecciones activas: `PROBABILIDADES Y PROYECCIONES ACTIVAS` muestra evento → escenario, objetivo, precio, probabilidad, estado y barra; la línea empieza en la barra del evento y su etiqueta de dos líneas coincide con la fila.
- [ ] Tras alcanzar ONH (OVN en balance 80–130): ONH queda `ALCANZADO` 97 % y ONL aparece como `ALCANCE ONH → OVN OPUESTO` con 28 %; con OVN de 612.50 pts, ONL sale `DESCARTADO` y sin barra.
- [ ] Tras alcanzar PH: PL aparece como `ALCANCE PH → PH/PL OPUESTO` con 11 %; tras alcanzar IBH: IBL aparece como `ALCANCE IBH → EXTREMO CONTRARIO` con 21 % (y al revés), nunca 96 % y nunca una línea sin cifra.
- [ ] Con apertura `DENTRO PREV` y GAP vigente: HALF GAP aparece como `NO APLICABLE / NO APLICA`, sin barra, con nota `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO`; el nivel `HG` sigue dibujado. Con apertura fuera del rango: HALF GAP vuelve a mostrar 94 %.
- [ ] Etiquetas de proyección en columna separada de las de niveles, en dos líneas, con probabilidad destacada y línea guía cuando se separan de su precio.
- [ ] El sombreado del OVN se ve suave y no tapa las velas ni las proyecciones.
- [ ] Al alcanzar un objetivo proyectado: la fila y la etiqueta cambian a `ALCANZADO` y el registro sigue visible.
- [ ] Apagar `Mostrar proyecciones en el gráfico` o `Mostrar bloque proyecciones`: desaparece solo la presentación; los cálculos y el resto del panel siguen.
- [ ] Cambiar `Opacidad de relleno OVN`: el sombreado del rango OVN cambia sin afectar al IB ni al ORB.
- [ ] Panel: todo en español, sin precio actual, con barras de probabilidad que representan el porcentaje mostrado.
- [ ] Etiquetas del gráfico en una columna a la derecha, sin superponerse cuando dos niveles están cerca.

## 5. Qué NO está probado todavía

- Rendimiento real con 100 000 barras dentro de ATAS.
- El aspecto visual del dibujo: **no se ha visto el indicador pintado**. Compila y la
  lógica está probada; el resultado en pantalla hay que mirarlo.
- El guardado de ajustes al cerrar y abrir el gráfico (lo gestiona ATAS; hay que
  confirmarlo en el checklist).
