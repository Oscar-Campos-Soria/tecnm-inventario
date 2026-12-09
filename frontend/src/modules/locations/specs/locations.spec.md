# Spec UI — Ubicaciones

Contrato backend: ../../../../../backend/Modules/Locations/specs/locations.spec.md

## Propósito
Navegar el árbol de ubicaciones (Edificio, Planta, Área, Rack) y administrarlo: alta, edición y baja.

## Rutas y permisos
- `/locations` (menú "Ubicaciones", grupo Equipos, orden 30): requiere `locations.view` (todos los roles).
- `/locations/:locationId`: detalle (sin entrada de menú).
- Crear, editar y eliminar requieren `locations.manage` (ADMIN).

## Flujos
- Vista Mapa (por omisión): tarjetas por nivel con silueta, conteos por rama y `?en=<id>`.
- Vista Árbol (`?vista=arbol`): nodos plegables con búsqueda.
- Detalle: breadcrumb con enlaces, datos generales, activos de la ubicación, "Editar" y "Eliminar".
- Alta y edición en `LocationFormModal`; baja con `ConfirmDeleteModal`.

## Reglas de UI
- El código admite hasta 40 caracteres, el nombre hasta 150, y el código no se edita tras crear.
- Al editar, el padre no puede ser la propia ubicación ni una descendiente.
- Con búsqueda activa se muestran coincidencias y sus ancestros; sin coincidencias: "Sin resultados para «…»."
- Estados: "Cargando ubicaciones…", "Sin ubicaciones" y "Cargando ubicación…".
- Un 409 recarga y avisa; un 400 de negocio (tiene sub-ubicaciones o activos) se muestra tal cual.
- Las escrituras envían `expectedVersion`.

## Criterios de aceptación
- [ ] Alternar Mapa y Árbol conserva la ubicación elegida.
- [ ] Un usuario sin `locations.manage` no ve botones de crear, editar ni eliminar.
- [ ] El selector de padre excluye la ubicación y sus descendientes.
- [ ] Eliminar una ubicación con hijos o activos muestra el motivo.
- [ ] Un conflicto de versión recarga los datos y avisa.
