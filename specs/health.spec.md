# Spec — Salud de la API y rutas inexistentes

Contrato del [template institucional TecNM](https://github.com/RubenTecNM/TecNM_Project_Template) (`specs/health.spec.md`),
ampliado con el estado de la base de datos que usa el CLI `tecnm`.

## API

| Método y ruta | Acceso | Respuesta |
| --- | --- | --- |
| `GET /api/health` | Público | `200 {"status":"ok","database":"ok"}`; si PostgreSQL no responde, `503 {"status":"degradado","database":"sin conexión"}` |
| Cualquier `/api/...` no registrada | Público | `404` ProblemDetails (`title: "Recurso no encontrado"`), no `401` |

- El health check no devuelve datos del inventario.
- Diferencia con el template: aquel no valida dependencias; este sí revisa la BD porque `tecnm instalar` y el
  sandbox esperan a que la API pueda atender.

## Criterios de aceptación

- [x] `GET /api/health` responde 200 con la API y la BD arriba
- [x] Ruta de API inexistente responde 404 sin sesión

## Implementación

`backend/Program.cs` (`MapGet("/api/health")` y `MapFallback("/api/{**rest}")`).
