# Plan — FASE 2: Núcleo de activos

**Objetivo:** completar el ciclo de vida del activo y sus entidades satélite, cerrando las funcionalidades backend pendientes y preparando los endpoints que consumirá el SPA.

## Alcance

### Activos
- [x] CRUD, máquina de estados y filtros base
- [x] Movimientos de ubicación (`asset_movements`) con historial inmutable
- [x] Asignaciones a usuarios (`asset_assignments`) con una activa por activo y devolución
- [ ] Endpoint de búsqueda global (pendiente)
- [ ] Escáner QR: generación de código y endpoint de resolución
- [ ] Escáner QR: generación de código y endpoint de resolución

### Módulos satélite
- [ ] Componentes con historial de actualizaciones (`Modules/Components`)
- [ ] Software y control de licencias (`Modules/Software`)
- [ ] Mantenimiento preventivo/correctivo + calendario (`Modules/Maintenance`)
- [ ] Baja formal de activos con acta (`Modules/Disposals`)
- [ ] Carga masiva Excel/CSV con validación (`Modules/BulkImport`)
- [ ] Adquisiciones, proveedores y garantías (`Modules/Acquisitions`)
- [ ] Historia/timeline y reportes (`Modules/History`, `Modules/Reports`)
- [ ] Métricas de dashboard (`Modules/Dashboard`)

### Pruebas
- [ ] Tests unitarios de validadores y reglas de transición de estado
- [ ] Tests de integración contra PostgreSQL en Docker

## Criterios de salida

- Todos los endpoints de `specs/*.spec.md` implementados y probados
- API consumible desde el SPA (FASE 3)

## Estado: 🟡 En progreso

Completado: Assets (CRUD + estado + movimientos + asignaciones), Locations, Incidents, Documents, Catalogs, Roles, Users (listado).
Pendiente: Maintenance, Disposal, Components, Software, BulkImport, History, Reports, Dashboard.
