# AI SCENARIOS — ATAS

Sistema independiente de contexto de mercado, escenarios operativos y proyección
de oportunidades para NQ / MNQ. Trabaja **sobre** Session Intelligence: no lo
modifica, no lo sustituye y no lo recompila desde aquí.

## Estado

| Fase | Contenido | Estado |
|---|---|---|
| Fase 1 | Research & code audit: indicador original, metodología, API de ATAS, arquitectura | **hecho (solo documentación)** |
| Fase 2 | Data integration: puente de datos verificado contra el indicador original | pendiente |
| Fase 3 | Context engine determinista | pendiente |
| Fase 4 | Scenario engine: familias, estados, invalidaciones | pendiente |
| Fase 5 | Entry projection: zonas (nivel A) y setups completos (nivel B) | pendiente |
| Fase 6 | AI reasoning engine con trazabilidad | pendiente |
| Fase 7 | Visualización: dashboard y capas del gráfico | pendiente |
| Fase 8 | Testing y validación | pendiente |

**No hay código de AI SCENARIOS todavía.** La Fase 1 no modifica ningún archivo de
`SessionIntelligence/` (solo se corrigió el documento de reglas por el Issue #2). El
plan técnico de la Fase 2 está listo y espera la confirmación del merge del PR.

## Documentos de la Fase 1

- [`docs/01-auditoria-indicador-original.md`](docs/01-auditoria-indicador-original.md) — qué hace Session Intelligence, qué datos deja disponibles y qué falta.
- [`docs/02-mapa-metodologia-codigo.md`](docs/02-mapa-metodologia-codigo.md) — correspondencia regla documentada ↔ función real, con contradicciones y huecos.
- [`docs/03-integracion-atas.md`](docs/03-integracion-atas.md) — opciones de conexión con ATAS evaluadas y la decisión tomada.
- [`docs/04-arquitectura-propuesta.md`](docs/04-arquitectura-propuesta.md) — arquitectura propuesta de AI SCENARIOS (motores, estados, eventos, interfaz).
- [`docs/05-material-pendiente.md`](docs/05-material-pendiente.md) — material pendiente y parámetros confirmados (68 % de valor, P-09, Normal Variation, inventario OVN, Poor/Weak, regla del 50 %, Neutral Day, order flow).
- [`docs/06-plan-fase2.md`](docs/06-plan-fase2.md) — plan técnico de la Fase 2: proyecto, capa de datos, contrato JSON de eventos para la IA y prueba de paridad exacta contra Session Intelligence.

## Reglas que no se rompen

1. El indicador original (`SessionIntelligence/`) no se modifica.
2. Las probabilidades del curso se conservan con su texto y su fuente. Nunca se
   reinterpretan como probabilidad de ganar una entrada.
3. El motor de reglas decide condiciones objetivas; la IA solo interpreta y explica
   datos que ya existen. La IA no inventa precios, niveles ni probabilidades.
4. Si falta un dato o una regla, el sistema lo dice (`INDETERMINADO`, `WAIT / NO TRADE`)
   en lugar de rellenar el hueco.
5. El sistema no envía órdenes.
