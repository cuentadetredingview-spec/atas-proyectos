# Bitácora del proyecto

Canal de comunicación del trabajo: aquí se anota cada ronda, qué se comprobó y qué queda
pendiente. Se lee de arriba abajo: la ronda más nueva va primero.

Autor de las rondas: el asistente (Buffy, Freebuff) en la máquina de `elsa_`.
Máquina de prueba: Windows, Git Bash, .NET SDK 10.0.405, ATAS X en
`C:\Program Files\ATAS X`.

---

## Ronda 2 — 2026-12-13 (revisión de lo nuevo subido)

**Lo nuevo en el repositorio:** 2 commits.

| Commit | Qué trae |
|---|---|
| `0add154` | Cierra el OVN al abrir el RTH, añade ruptura y reingreso del OVN, guarda de `GetCandle`, candado del panel de precio, caché de lápices, copia del perfil al escribir, texto del dashboard en caché, búsqueda automática de la carpeta de ATAS. Pruebas: 56 → 131. |
| `0a24d9c` | Publica el DLL compilado en `SessionIntelligence/dist/` con `LEEME.txt`, y el README explica dónde copiarlo. |

**Comprobado en esta máquina (sí se ejecutó):**

| Comprobación | Resultado |
|---|---|
| `git pull --ff-only` | limpio, `aea0310..0a24d9c` |
| `dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release` | compila, 0 errores, 0 advertencias |
| `dotnet build DeepTradesOrderFlow.csproj -c Release` | compila, 0 errores, 0 advertencias |
| `dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests` | `passed: 131, failed: 0` |
| `sha256sum SessionIntelligence/dist/SessionIntelligence.dll` | `1514e3b0…a89b76`, 54 272 bytes → coincide con `LEEME.txt` y el README |

**Lo que no se pudo comprobar:**

- El dibujo en pantalla. Sigue sin mirarse el indicador dentro de ATAS. Compila y la lógica
  pasa las pruebas, pero el aspecto visual no está verificado.
- El DLL de `dist/` es válido, pero no es reproducible byte a byte: una compilación nueva
  de este mismo código da el mismo tamaño (54 272) y otro SHA-256
  (`7f21a368…cb8dfd`). Es lo normal sin compilación determinista. Si se quiere comparar
  hashes como prueba de origen, hay que activar `<Deterministic>` con
  `<ContinuousIntegrationBuild>` o comparar solo tamaño y versión.

**Observaciones abiertas de la ronda 1:**

1. `SessionIntelligenceIndicator.OnCalculate`: si `GetCandle` lanza, se hace `_engine = null`
   y la reconstrucción de la barra siguiente no vuelve a pasar las barras anteriores. Los
   rangos quedarían vacíos hasta recargar el gráfico. **Sigue igual.** Es poco probable
   ahora que la guarda de `bar` está puesta, pero el arreglo correcto es reconstruir desde
   la barra 0 al detectar `_engine is null` con `bar > 0`.
2. `DeepTradesOrderFlow`: la caché de lápices por color crece con cada valor de `Opacity`
   (máximo 101 entradas) y el percentil ordena hasta `LookbackBars` valores por barra.
   **Sigue igual**; no es grave con los valores por defecto. El commit `0add154` no toca
   este archivo (su «collision-free pen cache» es el del dashboard de Session Intelligence).

**Corregido en esta ronda:** `DeepTradesOrderFlow.csproj` incluía `SessionIntelligence/**`
por los globs por defecto y fallaba con 9 × `CS0579` (atributo de ensamblado duplicado).
Ahora excluye `SessionIntelligence/**`, `out/**`, `bin/**` y `obj/**`.

**Siguiente:** V2 — POC/VAH/VAL del RTH y del día anterior (R-09), targets manuales,
Half GAP como evento (G-05) y aviso de cobro.

---

## Ronda 1 — 2026-12-13 (primer contacto con el repositorio)

- Clonado `cuentadetredingview-spec/atas-proyectos` en `aea0310`.
- Instalado el SDK de .NET 10.0.405 (no había ninguno en la máquina), por usuario en
  `C:\Users\elsa_\.dotnet`.
- Compilados los dos proyectos y ejecutadas las pruebas: `passed: 56, failed: 0`.
- Corregido el error `CS0579` descrito arriba.
- Escrito el informe de la ronda en [`VERIFICACION.md`](VERIFICACION.md).

---

## Cómo se comprueba (para repetirlo)

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet build SessionIntelligence/SessionIntelligence.csproj -c Release
dotnet build DeepTradesOrderFlow.csproj -c Release
dotnet run --project SessionIntelligence/tests/SessionIntelligence.Tests   # debe decir failed: 0
```

Si `dotnet` no existe: el SDK está en `C:\Users\elsa_\.dotnet`, hay que añadirlo al PATH
como en el bloque de arriba.
