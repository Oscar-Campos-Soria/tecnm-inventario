# Spec UI — Bajas

Contrato backend: ../../../../../backend/Modules/Disposals/specs/disposal.spec.md

## Propósito
Consultar los activos dados de baja. La baja se registra desde la ficha del activo (módulo assets, "Baja formal").

## Rutas y permisos
- `/disposals` (menú "Bajas", grupo Equipos, orden 50): el menú exige `assets.delete`; la lista la lee `assets.view`.

## Flujos
- Listar: folio, activo, motivo, fecha y quién registró, paginado ("Anterior" / "Siguiente").
- Buscar por folio o código (con retardo) y filtrar por motivo (catálogo `disposalReasons`).
- El acta en PDF se descarga desde la ficha del activo.

## Reglas de UI
- Carga: "Cargando bajas…".
- Vacío: "Aún no hay activos dados de baja." o, con filtros, "Ninguna baja coincide."
- Error de carga con `role="alert"`.
- Se ignoran respuestas viejas si el usuario cambió el filtro antes (solo cuenta la última petición).
- "Anterior" se deshabilita en la primera página y "Siguiente" en la última.

## Criterios de aceptación
- [ ] Buscar por folio o código reduce la lista.
- [ ] El filtro por motivo funciona y se puede combinar con la búsqueda.
- [ ] Sin resultados se muestra el mensaje correcto según haya filtros o no.
- [ ] El menú no muestra "Bajas" sin `assets.delete`.
- [ ] Un error del servidor se muestra sin romper la pantalla.
