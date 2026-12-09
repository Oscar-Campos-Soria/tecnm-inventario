# Spec UI — Asistente (Tecsito)

Contrato backend: ../../../../../backend/Modules/Assistant/specs/assistant.spec.md

## Propósito
Asistente de IA flotante que responde preguntas con datos reales del sistema, guía la creación de tickets y da un resumen a quien atiende tickets.

## Rutas y permisos
- No tiene rutas ni entrada de menú: el widget se monta en `app/layouts/MainLayout.vue`.
- Visible solo con `assistant.use`.
- Se oculta si `GET /api/assistant/status` indica que el modelo no responde.
- El resumen (`AdminBriefing`) es para quien atiende tickets (`tickets.manage`).

## Flujos
- Abrir el botón "Pregúntale a Tecsito", elegir una sugerencia (según las herramientas del rol) o escribir una pregunta; la conversación conserva memoria en el servidor.
- "Nueva conversación" borra la conversación actual.
- Cada respuesta puede mostrar "Consulté": las consultas hechas en palabras y, al abrirlas, la tabla con los datos obtenidos.
- Ticket guiado: asistente de 4 pasos ("Paso n de 4") que termina en un borrador.
- Borrador de ticket: "Crear ticket" (único punto que escribe, `POST /api/tickets`) o "Descartar".
- Resumen de administrador: tickets sin asignar y creados con Tecsito, con "Ver ticket" y "Asignármelo"; se refresca cada 60 s.

## Reglas de UI
- Nada se crea sin confirmación explícita del usuario en el borrador.
- Las respuestas se pintan como Markdown sencillo sin `v-html`, porque citan texto escrito por usuarios.
- El ícono es SVG con `currentColor` (claro y oscuro) y se anima mientras "escribe".
- La lógica del asistente guiado está cubierta por `ticketWizard.spec.ts`.

## Criterios de aceptación
- [ ] Sin `assistant.use` no aparece el botón flotante.
- [ ] Si el modelo no responde, el widget no se muestra.
- [ ] Las sugerencias corresponden a las herramientas del rol.
- [ ] El borrador de ticket solo se crea al pulsar "Crear ticket".
- [ ] "Nueva conversación" elimina la conversación en el servidor y limpia el panel.
- [ ] Las respuestas con texto de usuarios no ejecutan HTML.
