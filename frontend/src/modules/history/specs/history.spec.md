# Spec UI — Historial de auditoría

Contrato backend: ../../../../../backend/Modules/History/specs/history.spec.md

## Propósito
Consultar en solo lectura el registro de auditoría (`audit_log`, inmutable) y mostrar la línea de tiempo de un activo.

## Rutas y permisos
- `/history` (menú "Historial", grupo Sistema, orden 90): requiere `history.view` (solo ADMIN).
- La línea de tiempo de la ficha del activo usa el mismo permiso.

## Flujos
- Filtrar por tabla (`GET /api/history/tables`), id de registro, id de usuario y rango de fechas.
- Lista paginada de 25, más reciente primero; cada fila muestra quién, cuándo, la acción (INSERT/UPDATE/DELETE) y solo los campos que cambiaron.
- Ficha del activo: línea de tiempo con movimientos, asignaciones, incidentes, mantenimientos, baja y conteos (máximo 200 eventos).

## Reglas de UI
- Solo lectura: no hay acciones de edición ni borrado.
- Carga: "Cargando historial…"; vacío: "Sin movimientos con esos filtros."
- Error con `role="alert"`.
- Los snapshots nunca muestran secretos.
- "Anterior" y "Siguiente" se deshabilitan en los extremos.

## Criterios de aceptación
- [ ] Un usuario sin `history.view` no puede entrar a la ruta.
- [ ] Cada filtro reduce los resultados y se pueden combinar.
- [ ] Una actualización muestra únicamente los campos modificados.
- [ ] Con filtros sin coincidencias se muestra el mensaje de vacío.
- [ ] No existe ningún botón que modifique registros.
