# Spec UI — Software y licencias

Contrato backend: ../../../../../backend/Modules/Software/specs/software.spec.md

## Propósito
Administrar el catálogo de programas y sus licencias, y saber qué equipos las usan.

## Rutas y permisos
- `/software` (menú "Software", grupo Equipos, orden 65): requiere `software.manage` (ADMIN).
- Proveedor de la licencia: solo con `procurement.manage`.
- El software instalado por equipo se registra en la ficha del activo, no aquí.

## Flujos
- Pestaña Licencias (por omisión): búsqueda por programa y filtro "solo las que vencen en 30 días" (`?vencen=1`); cada fila muestra uso (`UsageBar`) y vigencia.
- "Equipos" abre el detalle: datos, clave enmascarada, buscador para asignar equipos, equipos vigentes con "Liberar" e historial.
- "Nueva licencia" y "Editar": tipo, equipos permitidos, vigencia, clave, proveedor y notas.
- Pestaña Programas: alta, edición y eliminación.

## Reglas de UI
- Uso en formato "3 de 10 en uso"; en naranja sin lugares; "Sin límite" si la cantidad está vacía.
- Asignar se deshabilita si la licencia está vencida o sin lugares.
- La clave es campo de contraseña; al editar, vacío conserva la guardada y "Quitar la clave guardada" la borra.
- Eliminar y liberar piden confirmación; no se elimina un programa con licencias o aún instalado.
- Estados: "Cargando licencias…", "Cargando programas…", "Ningún programa coincide con la búsqueda." o "Registra el primer programa para poder cargarle licencias."
- Un 409 recarga la lista y avisa "Otra persona modificó…".

## Criterios de aceptación
- [ ] El filtro de vencimiento muestra solo las licencias por vencer.
- [ ] No se puede asignar un equipo a una licencia vencida o llena.
- [ ] Editar sin tocar la clave no la borra.
- [ ] Liberar y eliminar solicitan confirmación.
- [ ] Un conflicto 409 recarga y avisa.
