# Spec UI — Adquisiciones

Contrato backend: ../../../../../backend/Modules/Acquisitions/specs/procurement.spec.md

## Propósito
Administrar las compras de equipo y los proveedores.

## Rutas y permisos
- `/procurement` (menú "Adquisiciones", grupo Gestión, orden 60): requiere `procurement.manage` (ADMIN).
- Las garantías por activo se ven en la ficha del activo (`AssetWarrantySection`), no aquí.

## Flujos
- Pestaña Compras: lista paginada (proveedor, orden de compra, factura, fecha, total, núm. de activos); "Ver" abre el detalle con los activos y su costo unitario.
- "Nueva compra": proveedor (opcional), OC, factura, fecha, montos, moneda, garantía y activos (buscador por código).
- Archivos de la compra (factura, orden); eliminar compra.
- Pestaña Proveedores: alta, edición de todos los campos y eliminación.

## Reglas de UI
- Moneda de 3 letras, MXN por omisión.
- Mínimo un activo, sin repetir; sin activos: "Sin activos todavía."
- Límites de campos del proveedor (nombre 180, contacto/teléfono/correo con su máximo).
- Eliminar pide confirmación (`¿Eliminar la compra …?` / `¿Eliminar al proveedor …?`) y es borrado lógico con `expectedVersion`.
- Estados: "Cargando compras…", "Sin compras registradas.", "Cargando proveedores…", "Sin proveedores registrados."
- La edición de proveedor conserva dirección y notas al no tocarlas.

## Criterios de aceptación
- [ ] No se puede guardar una compra sin activos ni con activos repetidos.
- [ ] La moneda acepta solo 3 letras.
- [ ] Eliminar compra o proveedor exige confirmación.
- [ ] Editar un proveedor no borra su dirección ni sus notas.
- [ ] Sin `procurement.manage` la ruta no está disponible.
