# Spec — Catálogos (Catalogs)

## Propósito

Listas de solo lectura para llenar los desplegables de cualquier formulario.

## Endpoints (`backend/Modules/Catalogs/`)

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `GET` | `/api/catalogs` | autenticado | Todos los catálogos en una respuesta |
| `GET` | `/api/catalogs/manufacturers` | autenticado | Fabricantes (`manufacturerId`, `name`) |
| `GET` | `/api/catalogs/manufacturers/{manufacturerId}/models?assetTypeId=` | autenticado | Modelos del fabricante; `assetTypeId` opcional filtra por tipo |

## Reglas

- Sin permiso específico: basta con haber iniciado sesión.
- `GET /api/catalogs` devuelve listas `{ id, code, name }`: `assetTypes`, `assetStatuses`, `locationTypes`, `incidentTypes`,
  `incidentPriorities`, `incidentStatuses`, `maintenanceTypes`, `movementReasons`, `assignmentTypes`, `componentTypes`,
  `disposalReasons`, `softwareTypes`, `licenseTypes`, `ticketCategories`.
- Se excluyen filas borradas (`is_deleted`); orden por nombre (estados y prioridades por id).
- Solo lectura: sin escrituras, auditoría ni `Idempotency-Key`.
