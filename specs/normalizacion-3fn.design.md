# Diseño — Normalización de la base a 3FN

Estado: **implementado** (2026-12-13). Opción A "el modelo manda" elegida por el usuario.

## Por qué

El usuario quiere que toda la base cumpla al menos la tercera forma normal. Una auditoría de las 56 tablas
(2026-12-13) encontró cinco dependencias transitivas o datos derivables; el resto ya cumple o guarda copias a
propósito (ver "Se quedan"). En la BD de desarrollo, 85,601 equipos tenían un fabricante distinto al de su modelo
y 92,226 un tipo distinto: el esquema permite la incoherencia y nada la detecta.

## Cambios

| # | Hoy | Dependencia | Queda |
|---|-----|-------------|-------|
| 1 | `assets.asset_type_id`, `assets.manufacturer_id` además de `assets.model_id` | `asset → model → tipo, fabricante` | `assets.model_id NOT NULL`; tipo y fabricante salen del modelo. `models.asset_type_id NOT NULL`. Sin modelo conocido → modelo **"Genérico"** de esa marca (o sin marca) y tipo |
| 2 | `acquisitions.total_amount` | `= subtotal + tax_amount` | se borra; el total se calcula en la respuesta |
| 3 | `acquisitions.warranty_start/_end` | duplica `asset_warranties` | se borran; la garantía vive solo en `asset_warranties` (la migración copia las que existan a cada equipo de la compra) |
| 4 | `asset_disposals.act_document_path` | sin uso; el acta vive en `documents` | se borra |
| 5 | `refresh_tokens.central_user_id` | `token → usuario → login LoginControl` (`UNIQUE(user_id, provider)`) | se borra; se lee de `user_external_logins` (`provider = 'logincontrol'`) |

`models`: la unicidad pasa de `(manufacturer_id, model_name)` a `(manufacturer_id, asset_type_id, model_name)
NULLS NOT DISTINCT` (un "Genérico" por marca y tipo; un modelo sin marca no se duplica).

## Reglas de la migración (`scripts/normalize-3nf.sql`, idempotente)

- Conserva lo que hoy se ve de cada equipo: tipo y fabricante del **equipo** ganan sobre los del modelo.
- Equipo sin modelo → "Genérico" de (su fabricante, su tipo), creado si no existe.
- Equipo cuyo modelo no cuadra con su tipo o su fabricante (ambos no nulos) → modelo con el mismo nombre para
  (su fabricante, su tipo), creado si no existe. Si el equipo no tenía fabricante, se queda el del modelo.
- Modelo sin tipo → el tipo más usado por sus equipos; sin equipos → `OTHER`.
- Después borra las columnas (solo si existen) y pone los `NOT NULL`. Toda la migración en una transacción.
- `database.sql` queda con la forma final y su vista `v_asset_summary` lee tipo y fabricante del modelo, así que
  corre antes y después de la migración.

## API

Sin cambios de forma para las pantallas: alta y edición siguen recibiendo `assetTypeId`, `manufacturerId?`,
`modelId?`, y las respuestas siguen trayendo tipo, fabricante y modelo. El servicio resuelve el modelo:
- con `modelId`: el modelo debe ser de ese tipo (y de ese fabricante si se manda) → si no, 400 con el motivo;
- sin `modelId`: usa o crea el "Genérico" de (fabricante, tipo).
Compras: se quita `totalAmount` de la entrada (la respuesta lo calcula) y los campos de garantía del formulario.

## Se quedan (no rompen 3FN)

Copias congeladas a propósito (ubicación esperada del levantamiento, estado antes/después del mantenimiento,
ubicación del ticket, contenido y SHA-256 del vale), `audit_log`, `documents` con dueño polimórfico (integridad por
trigger), estados como texto con CHECK, `asset_specifications` clave-valor.

## Fuera de alcance

`software.vendor` → FK a fabricantes; `is_current` → fecha de retiro; ligar componentes al mantenimiento.
