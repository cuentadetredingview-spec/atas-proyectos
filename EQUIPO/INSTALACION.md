# Instalación y primera prueba

## 1. Descarga

Del repositorio: `SessionIntelligence/dist/SessionIntelligence.dll` (versión 1.4.6.0).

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
DF1F1E371DC13AB8468435703D361C6185850ABF35489098489F40B8915082D2
```

El archivo mide 94 208 bytes y su versión es 1.4.6.0.

## 5. Cárgalo en el gráfico

1. Abre un gráfico de **NQ** o **MNQ**, temporalidad de 1 a 30 minutos.
2. Abre la lista de indicadores.
3. Agrega **Session Intelligence** (grupo *Clusters / Profiles / Levels*).

## 6. Primera revisión (5 minutos)

- [ ] Aparecen los rectángulos OVN, IB y ORB y las líneas de niveles.
- [ ] El dashboard está en la esquina superior derecha y no tapa las velas.
- [ ] La hora de Nueva York del dashboard coincide con el reloj de Nueva York.
- [ ] `RTH POC`, `RTH VAH`, `RTH VAL` tienen valores después de las 10:30.
- [ ] `HALF GAP` muestra `REACHED` o `WAITING` con un precio.
- [ ] Con un target configurado aparece la línea `T1` y la fila `TARGETS`.
- [ ] El bloque `PROBABILITIES` abre con `COURSE REFERENCE` / `NOT VERIFIED`.
- [ ] Cada fila del bloque se entiende sola y dice `DONE` o `NOT YET`.
- [ ] El panel no tapa las velas ni se sale del gráfico.
- [ ] Con `Debug mode (log)` activo aparece una línea por barra con la hora NY correcta.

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
