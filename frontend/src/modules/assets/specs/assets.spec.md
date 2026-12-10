# Spec UI — Activos

Contrato backend: ../../../../../backend/Modules/Assets/specs/assets.spec.md

## Propósito
Consultar el inventario de equipos, ver la ficha de cada activo con sus movimientos, asignaciones y secciones relacionadas, y mostrar a cada usuario sus propios equipos.

## Rutas y permisos
- `/assets` (menú "Activos", grupo Equipos): requiere `assets.view`.
- `/my-assets` (menú "Mis equipos"): se oculta a quien tiene `assets.view`; solo aparece si `GET /api/assets/mine` devuelve equipos.
- `/assets/:assetId`: ficha del activo (sin entrada de menú).
- Secciones de la ficha condicionadas por permiso: Componentes (`components.manage`), Software instalado (`software.manage`), "Reportar problema" (`tickets.create`), panel de ubicación (`locations.manage`, si no, se muestra "—").

## Flujos
- Listar: tabla paginada (código, tipo, estado, ubicación, serie, hostname) con búsqueda por código/serie/hostname y filtros de estado (botones; `?status=CODIGO`), tipo, ubicación (incluye sub-ubicaciones) y "incluir dados de baja".
- Imprimir etiquetas: elegir equipos con casillas (se conservan entre páginas, máximo 90) y descargar el PDF de etiquetas con QR.
- Ficha: datos generales, movimientos (paginados + registrar), asignaciones (registrar + devolver), documentos, mantenimiento, garantía, componentes, software, línea de tiempo y baja formal con "Descargar acta (PDF)".
- Mis equipos: tarjetas con estado, ubicación, desde cuándo y tickets del equipo; "Reportar problema" abre `/tickets?nuevo=1&assetId=N`.
- Componentes: agregar, reemplazar, retirar y eliminar capturas erróneas, con historial plegable.
- Software: registrar instalación (otra versión reemplaza la vigente) y desinstalar; si el equipo sigue ocupando licencia se avisa con enlace a `/software`.
- Asignar a alguien que no existe localmente: con `users.import` (solo ADMIN), "¿No aparece? Buscar en LoginControl" (`AssetDirectoryLookup`) consulta `GET /api/users/directory?q=` (correo, matrícula o nombre completo, mínimo 3 caracteres) y muestra nombre, correo y datos de alumno. Con `localUserId` el botón "Seleccionar" usa ese id; sin él, "Dar de alta y seleccionar" llama `POST /api/users/directory/{centralUserId}/import` (idempotente) y selecciona el `userId` devuelto, avisando "Se dio de alta a …" si `created`. Estados: cargando, sin resultados ("No se encontró a nadie en LoginControl con ese dato.") y error con el mensaje del backend (p. ej. 503).

## Reglas de UI
- El movimiento exige un destino distinto a la ubicación actual.
- El selector de usuario tiene búsqueda (primeros 50).
- Un 409 en movimiento, asignación o devolución recarga la ficha y avisa.
- Una sola asignación activa por activo (el servidor bloquea duplicados y se muestra su mensaje).
- En activos dados de baja se ocultan las acciones de componentes y software.
- Documentos de la ficha son de solo lectura (ver y descargar).

## Criterios de aceptación
- [ ] Filtrar por estado, tipo y ubicación actualiza la tabla y respeta `?status=`.
- [ ] Un usuario sin `assets.view` ve "Mis equipos" y no "Activos".
- [ ] Registrar un movimiento a la misma ubicación actual no es posible.
- [ ] Ante un 409 la ficha se recarga y se muestra el aviso.
- [ ] Las etiquetas se descargan en PDF con los equipos elegidos.
- [ ] Un activo dado de baja no ofrece agregar componentes ni registrar software.
