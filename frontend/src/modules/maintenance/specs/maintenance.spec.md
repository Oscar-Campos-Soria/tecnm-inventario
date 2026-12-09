# Spec UI — Mantenimiento

Contrato backend: ../../../../../backend/Modules/Maintenance/specs/maintenance.spec.md

## Propósito
Programar, iniciar, completar, cancelar y consultar mantenimientos de activos, incluido el registro retroactivo de lo ya hecho.

## Rutas y permisos
- `/maintenance` (menú "Mantenimiento", grupo Soporte, orden 45): `maintenance.view`; pestañas `?tab=calendario|lista`, `days` y filtros en la URL.
- `/maintenance/:maintenanceId`: detalle; `maintenance.view`.
- `maintenance.manage` (ADMIN): altas, iniciar, completar, cancelar, editar, técnicos y evidencias.
- `maintenance.delete` (ADMIN): eliminar (borrado lógico).

## Flujos
- Calendario: vencidos, próximos y preventivos sin programar (ventana 30/60/90 días).
- Lista paginada con filtros de estado, tipo, técnico, desde/hasta, búsqueda y "solo abiertos".
- Alta: "Programar mantenimiento", "Iniciar ahora" y "Registrar" (desde la ficha del activo).
- Detalle según estado: PROGRAMADO (iniciar, editar, cancelar, eliminar), EN_CURSO (completar, editar, cancelar), COMPLETADO o CANCELADO (solo eliminar con permiso).
- Tras iniciar, completar o cancelar se avisa el estado en que queda el activo.
- Evidencias del mantenimiento con `DocumentList` (solo con manage).

## Reglas de UI
- Toda escritura envía la `version` vista; un 409 de versión muestra el mensaje y "Recargar" (nunca reintenta solo); un 409 por documentos al borrar se muestra sin "Recargar".
- Los botones se deshabilitan mientras se envía (sin doble envío).
- Programar con fecha pasada avisa "La fecha ya pasó, quedará como vencido."
- Costo mayor o igual a 0, máximo 2 decimales, con punto decimal.
- Motivo de cancelación obligatorio, máximo 500 caracteres, con contador.
- Editar con campos vacíos avisa que se borrarán técnico y descripción.
- "Iniciar ahora" se oculta si el activo ya tiene uno EN_CURSO.

## Criterios de aceptación
- [ ] Cada estado muestra solo las acciones permitidas por sus permisos.
- [ ] El conflicto de versión muestra "Recargar" y actualiza el detalle.
- [ ] Cancelar sin motivo no se envía.
- [ ] Las pestañas y filtros se conservan al recargar la URL.
- [ ] El registro retroactivo con fecha de hoy no queda en el futuro.
