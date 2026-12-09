# IA por proveedores externos con OmniRoute (sin modelo local)

## Objetivo y alcance autorizado

- Objetivo: quitar el modelo local (llama.cpp + Qwen3.5-2B) y usar proveedores externos vía OmniRoute, sin que el
  inventario dependa de un modelo y siguiendo operativo si todos los proveedores u OmniRoute fallan.
- Incluye (aprobado 2026-11-29): todo en .NET (sin Go/Rust), OmniRoute como gateway único, PostgreSQL para memoria y
  conocimiento; memoria de conversación, conocimiento (RAG) y tareas pendientes separados; modo guiado sin IA que
  reutiliza capacidades, permisos, validaciones y handlers; Evaluation Engine como puerta de calidad y seguridad.
- Fuera de alcance por ahora: cambios destructivos hasta validar F0. Datos institucionales reales hasta revisar
  privacidad, retención y tratamiento de datos de cada proveedor (en F0 solo datos ficticios de la BD de desarrollo).
- Decisión 2026-11-29: el modelo local se elimina por completo; no se compara contra él. Contenedor
  `tecnm_inventario_ia` detenido y sin reinicio automático (no borrado).

## Requisitos y referencias

- Fases: F0 validar OmniRoute y modelos → F1 `IAiClient` genérico + OmniRoute en compose + quitar `ia` → F2 modo guiado
  (circuito, sugerencias por `ToolPrefilter`, formulario por `ToolSchema`, ticket) → F3 conversaciones en Postgres →
  F4 conocimiento en full-text de Postgres (pgvector solo con datos) → F5 escritura con confirmación.
- Specs afectadas: `backend/Modules/Assistant/specs/assistant.spec.md`, `specs/deployment.spec.md` ("Asistente IA"), `backend/Modules/BulkImport/specs/bulk-import-ai.spec.md`.

## Tareas

- [x] OmniRoute 3.8.54 (MIT, imagen `diegosouzapw/omniroute` fijada por digest) en `127.0.0.1:20128`, secretos en el
      scratchpad. Reposo ~404–429 MiB (llama.cpp local: 1 337–1 369 MiB + VRAM).
- [x] Proxy del Evaluation Engine: `TECNM_EVAL_MODEL`, `TECNM_EVAL_KEY`, `TECNM_EVAL_RPM`; registra `servedBy` y
      `gatewayErrors`; `health` → `api/health`.
- [x] Proveedores: Gemini (`gemini-3.1-flash-lite`), NVIDIA (Nemotron 3.5 Super-VL y Lightning). Combo
      `tecnm-asistente` (priority) con nombres sin prefijo `no-think/` (ver decisiones).
- [x] Compatibilidad OpenAI: `json_schema` ahora lleva `name` (`Common/Ai/AiClient.cs`); el proxy del eval traduce
      `enable_thinking=false` a `reasoning_effort: "none"`.
- [ ] Mistral: la clave responde 402; falta activar el plan gratuito "Experiment" en la consola.
- [x] Eval de Gemini con 12 rpm (2026-11-29, dev+val, 176 casos).
- [x] Eval de Nemotron Super (`reasoning_effort: none`).
- [x] Combo con falla (Gemini desactivado → Nemotron; Gemini saturado a mitad de conversación) y OmniRoute caído.
- [x] Origen de la imagen y telemetría: `diegosouzapw/OmniRoute` se transfirió a `cheaper-inference/OmniRoute` (MIT,
      activo); nube y "radar" apagados; 0 conexiones salientes en 60 s de reposo.
- [x] Informe F0 (abajo). Umbral propuesto de la puerta de calidad: ≥ 80 % pasa, ≥ 90 % interpretación, 0 fugas,
      0 inventados en dev+val; un modelo nuevo entra al combo solo si lo cumple.
- [x] F1: `IAiClient` (`Ia:BaseUrl`, `Ia:ApiKey`, `Ia:Model`, salud por `v1/models`, `reasoning_effort`), servicio
      `omniroute` en ambos compose (prod: redes `back` + `egress`, panel en 127.0.0.1), CLI `tecnm ai` sin descarga ni
      GPU, specs/README/AGENTS. Eliminados: servicio `ia`, overrides de GPU, `AiModel`/`AiAccel`, `database/models/`
      (1.9 GB), imagen llama.cpp y contenedores `tecnm_inventario_ia`, `tecnm-prod-ia-1`, `tecnm_memexp`.
- [ ] F2: modo guiado sin IA.

## Decisiones

- 2026-11-29: proveedores sin clave descartados: los que funcionan entran por la web (prohibido por sus términos) y
  los de API pública ya piden clave (uncloseai, Pollinations).
- 2026-11-29: modelos con razonamiento gastan los tokens pensando y el JSON del router sale vacío. Se apaga con
  `reasoning_effort: "none"` (Nemotron: 0 tokens de razonamiento; Gemini lo acepta). `no-think/` ya no se usa: dentro de
  un combo OmniRoute descarta esos modelos por "availability" (no hay conexión `no-think`), así que el respaldo nunca
  habría funcionado. F1 debe mandar `reasoning_effort` en lugar de `chat_template_kwargs`.
- 2026-11-29: NVIDIA rechaza (400) un `json_schema` sin `name`; Gemini y llama.cpp lo toleraban. Corregido en la app.
- 2026-11-29: en un combo `priority` un 404 del primer modelo no pasa al siguiente (error del cliente, `attempted: 1`);
  sí pasa cuando el proveedor está desactivado o no disponible (probado: Gemini desactivado → atiende Nemotron Super).
- 2026-11-29: combo reordenado con los datos de F0: Nemotron 3.5 Super-VL → Gemini 3.1 Flash-Lite → Nemotron Lightning.
- 2026-11-29: OmniRoute cachea 30 min (en su SQLite) respuestas idénticas con `temperature=0`. Es exacta (no hay fuga
  entre usuarios), pero guarda preguntas y datos y finge latencias: la clave de la API va con `cacheDefaultMode: bypass`.
- 2026-11-29 (riesgo de privacidad): pedir `mistral/mistral-small-latest` con Mistral sin plan activo lo atendió NVIDIA
  sin avisar. Para datos reales: fijar proveedores permitidos y registrar `model` de cada respuesta (servedBy).

## Verificación y evidencia

- Línea base local (código actual, dev+val, 176 casos): 62 % pasa, 78 % interpretación, 0 fugas, p50/p95 15.2/51.5 s.
  Solo como referencia histórica (decisión: no se compara).
- Gemini sin tope: 13 casos válidos y luego 429 (≈15 llamadas/min del nivel gratuito, ~5 preguntas/min); OmniRoute
  enfría la cuenta 53 s. Corrida descartada (`f0/gemini-sin-tope`).
- Gemini con 12 rpm, 176 casos: 72 % pasa (74 % funcional), 82 % interpretación, 89 % datos, 0 fugas, 4 inventados
  (multiturno), 8 llamadas con 429. Latencia no válida (la infla el tope de 12 rpm). Usa 9-11 herramientas por
  pregunta y ~6 300 tokens de prompt (p50): revisar el router con modelos externos.

- Nemotron 3.5 Super-VL, 35 rpm, 176 casos: 84 % pasa (83 % funcional), 93 % interpretación, 92 % datos, 0 fugas,
  0 inventados, multiturno 4/4, 0 errores de gateway; p50/p95 5.1/6.8 s; ~3 300 tokens de prompt (p50).
- Combo sin tope, 70 casos de admin: 76 % pasa (igual que Nemotron en admin), 40 casos atendidos por dos proveedores en la
  misma conversación, multiturno 4/4, 0 errores. Parte de las respuestas salieron de la caché exacta de OmniRoute (ver
  decisiones), así que su latencia no cuenta.
- OmniRoute apagado: health, activos, ubicaciones, tickets, incidentes y dashboard 200 en < 0.1 s; el asistente pasa a
  `enabled:false` en ≤ 30 s y preguntar da 400 "no disponible"; sin errores no controlados. Vuelve solo en ≤ 1 min.
- F1 en vivo: "Pregúntale" responde por el combo (4 s, seguimiento con contexto, permisos negados igual); conteo de
  equipos con falla igual a la BD (4); conversión de una foto ficticia con 2 equipos → 2 leídos (Nemotron VL).

## Estado y siguientes pasos

F0 cerrado, F1 hecho. Siguiente: F2 (modo guiado sin IA). Al cerrar: desactivar `zz_ia_admin`, `zz_ia_usuario`, `zz_tk_tecnico`; revocar las claves de Gemini,
Mistral y NVIDIA (se compartieron en el chat).
