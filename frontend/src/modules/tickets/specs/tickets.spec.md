# Spec UI — Tickets (mesa de ayuda)

Contrato backend: ../../../../../backend/Modules/Tickets/specs/tickets.spec.md

## Propósito
Que cualquier usuario levante solicitudes de soporte y les dé seguimiento, y que los técnicos las atiendan desde una bandeja.

## Rutas y permisos
- `/tickets` (menú "Tickets", grupo Soporte, orden 15): requiere `tickets.create` (todos los roles); título "Mis tickets" o, con `tickets.manage`, "Bandeja de tickets".
- `/tickets?nuevo=1&assetId=N`: abre "Nuevo ticket" con el equipo elegido.
- `/tickets/:ticketId`: detalle; el servidor decide la visibilidad (ticket ajeno: 404).
- `tickets.manage` (ADMIN): asignar, prioridad, esperar respuesta, resolver, notas internas; crear o ligar incidente requiere además `incidents.create`.
- La insignia del menú muestra tickets sin asignar (staff) o los que esperan respuesta del usuario.

## Flujos
- Lista con pestañas por rol (usuario: Abiertos, Por confirmar, Todos; técnico: Pendientes, Sin asignar, Asignados a mí, Resueltos, Todos), búsqueda por título y filtro por tipo.
- Nuevo ticket: tipo, título, detalles, urgencia (Normal, Alta, Urgente), equipo opcional y foto o PDF opcional (hasta 5 MB) que se sube tras crear.
- Detalle: hilo de conversación, comentarios, archivos, línea de tiempo, datos con tiempos y panel del equipo (`assets.view`).
- Usuario: cancelar, confirmar solución o reabrir ("¿Quedó bien?").
- Técnico, panel "Atención": asignar, cambiar prioridad, esperar respuesta, resolver, nota interna, crear o ligar incidente.

## Reglas de UI
- Urgencia Baja solo la fija el técnico.
- Prioridad Crítica con franja roja y "Urgente"; Alta en naranja; "El técnico necesita tu respuesta" resaltado.
- Notas internas en ámbar con candado; mensajes del sistema al centro.
- Cambios con `expectedVersion`: un 409 recarga el ticket.
- Error de ticket ajeno: "Ticket no encontrado".

## Criterios de aceptación
- [ ] Cada rol ve sus pestañas y la bandeja correspondiente.
- [ ] "Reportar problema" abre el modal con el equipo preseleccionado.
- [ ] Un archivo mayor a 5 MB se rechaza.
- [ ] Las notas internas solo las ve quien tiene `tickets.manage`.
- [ ] Un 409 al asignar o cambiar estado recarga el detalle.
