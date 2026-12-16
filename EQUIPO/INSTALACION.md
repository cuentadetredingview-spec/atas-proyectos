# Instalación y primera prueba

## 1. Descarga

Del repositorio: `SessionIntelligence/dist/SessionIntelligence.dll` (versión 1.6.1.0).

## 2. Desbloquea el archivo

Windows marca los archivos que vienen de Internet. Un DLL marcado puede no cargar.

- Botón derecho → **Propiedades** → marca **Desbloquear** → Aplicar.
- O en PowerShell, en la carpeta del archivo: `Unblock-File .\SessionIntelligence.dll`

## 3. Copia el DLL en la carpeta correcta

| Plataforma | Carpeta |
|---|---|
| ATAS X (Windows) | `%APPDATA%\ATAS X\Indicators` |
| ATAS clásico (Windows) | `%APPDATA%\ATAS\Indicators` |

`%APPDATA%` es `C:\Users\<tu usuario>\AppData\Roaming`. Si la carpeta `Indicators` no
existe, créala. La carpeta `Extensions` de al lado también sirve. Deja **una sola copia**.

Alternativa sin tocar carpetas: en la ventana de indicadores, botón **Add custom
indicator** (abajo a la izquierda) y elige el archivo.

## 4. Confirma el archivo

En PowerShell, en la carpeta del DLL:

```powershell
Get-FileHash .\SessionIntelligence.dll -Algorithm SHA256
```

Debe decir:

```
1A1A95755BB99AE57E5F3F7E2A97397C84CABD7548B8F942366E571E53D5106F
```

El archivo mide 122 368 bytes y su versión es 1.6.1.0.

## 5. Cárgalo en el gráfico

1. Abre un gráfico de **NQ** o **MNQ**, temporalidad de 1 a 30 minutos.
2. Abre la lista de indicadores.
3. Agrega **Session Intelligence** (grupo *Clusters / Profiles / Levels*).

## 6. Primera revisión (5 minutos)

- [ ] Aparecen los rectángulos OVN, IB y ORB y las líneas de niveles.
- [ ] El panel `INTELIGENCIA DE SESIÓN` está en la esquina superior derecha, en español y sin precio actual.
- [ ] La hora de Nueva York del panel coincide con el reloj de Nueva York.
- [ ] `POC RTH`, `VAH RTH`, `VAL RTH` tienen valores después de las 10:30.
- [ ] `HALF GAP` muestra `ALCANZADO` o `ESPERANDO` con un precio.
- [ ] Con un objetivo configurado aparece la línea `T1` y la fila en `OBJETIVOS`.
- [ ] El bloque `PROBABILIDADES` abre con `REFERENCIA DEL CURSO` / `NO VERIFICADO` y cada fila tiene su barra.
- [ ] Cada fila de probabilidad dice `CUMPLIDO`, `PENDIENTE` o su estado detallado.
- [ ] Tras activarse un evento aparece `PROBABILIDADES Y PROYECCIONES ACTIVAS` con evento → escenario, objetivo, precio, probabilidad, estado y barra.
- [ ] Al alcanzar ONH (OVN en balance 80–130) ONL pasa a `OVN OPUESTO` con 28 %; tras alcanzar PH, PL pasa a 11 %; tras alcanzar IBH, IBL pasa a `EXTREMO CONTRARIO` con 21 % (y al revés), nunca 96 %.
- [ ] Con apertura `DENTRO PREV` y GAP vigente, HALF GAP queda `NO APLICABLE` con nota `SIN CONDICIÓN: REQUIERE APERTURA FUERA DEL RANGO PREVIO` y sin 94 %; el nivel `HG` sigue dibujado. Con apertura fuera del rango previo, HALF GAP muestra 94 %.
- [ ] Las etiquetas de niveles y las de proyecciones están en columnas separadas a la derecha, en dos líneas las de proyección, sin superponerse y con línea guía si se separan de su nivel.
- [ ] El sombreado del OVN se ve suave y no tapa las velas ni las proyecciones.
- [ ] El panel no tapa las velas ni se sale del gráfico.
- [ ] Con `Modo diagnóstico (log)` activo aparece una línea por barra con la hora NY correcta.

Para el modo de diagnóstico y la revisión visual completa, sigue la sección 4 de
`SessionIntelligence/docs/05-plan-de-pruebas.md` y los pasos de prueba de este canal.

## 7. Si algo falla

Abre el log de ATAS y copia las últimas líneas. ATAS anota ahí un DLL rechazado.

Escríbelo en `EQUIPO/CANAL.md`, sección **Respuestas**, con este formato:

```
Fecha:
ATAS: (versión, abajo a la derecha de la ventana principal)
Instrumento: (NQ / MNQ)
Temporalidad: (1m / 5m / ...)
Esperaba:
Vi:
Log de ATAS:
```

No hace falta que abras un issue: el archivo del canal es suficiente y queda en el repo.
