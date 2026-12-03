# Scripts de inicialización de base de datos

Ejecutar **en este orden** contra la base de datos (`database/docker-compose.yml`,
puerto 5433):

```bash
# 1. Esquema completo (raíz del repo)
psql "$DATABASE_URL" -f ../database.sql

# 2. Seeds y permisos
psql "$DATABASE_URL" -f seed-database.sql          # catálogos (tipos, estados, fabricantes, modelos, ubicaciones…)
psql "$DATABASE_URL" -f seed-permissions.sql       # matriz de permisos RBAC
psql "$DATABASE_URL" -f seed-documents.sql         # tipos/registros de documentos
psql "$DATABASE_URL" -f add-procurement-permission.sql
psql "$DATABASE_URL" -f add-incidents-permissions.sql
psql "$DATABASE_URL" -f seed-users-view-permission.sql   # permiso users.view (selector de asignaciones)
psql "$DATABASE_URL" -f add-auth-sessions.sql      # refresh_tokens + user_external_logins (cookies HttpOnly, login federado)
psql "$DATABASE_URL" -f add-logincontrol-provider.sql   # user_external_logins acepta provider logincontrol (login central TecNM)
psql "$DATABASE_URL" -f add-tickets.sql           # mesa de ayuda: tickets, comentarios, categorías, permisos tickets.*, adjuntos TICKET
# add-maintenance-fields.sql: OBSOLETO, no se ejecuta (lo sustituye add-maintenance-workflow.sql, más abajo)
psql "$DATABASE_URL" -f add-inventory-counts.sql        # levantamiento físico: columnas, motivo AJUSTE_INVENTARIO, permiso inventory.manage
psql "$DATABASE_URL" -f add-admin-permissions.sql       # users.manage e history.view (solo ADMIN)
psql "$DATABASE_URL" -f add-user-permission-grants.sql  # permisos delegados a un usuario (users.manage), con fecha de vencimiento si se pide
psql "$DATABASE_URL" -f add-locations-view-permission.sql   # permiso locations.view (solo lectura de ubicaciones, todos los roles)
psql "$DATABASE_URL" -f add-assistant-permission.sql    # assistant.use (asistente IA, todos los roles)
psql "$DATABASE_URL" -f add-assistant-ticket-permission.sql   # assistant.tickets.propose (borrador de ticket por IA: RESPONSABLE_AREA, USUARIO_GENERAL)
psql "$DATABASE_URL" -f restrict-general-user.sql       # USUARIO_GENERAL sin assets.view ni incidents.create (ve "Mis equipos")
psql "$DATABASE_URL" -f deactivate-system-account.sql   # cuenta técnica "system" inactiva (no inicia sesión)
psql "$DATABASE_URL" -f add-users-manage-permission.sql   # permiso users.manage (alta de usuarios)
psql "$DATABASE_URL" -f add-app-users-lower-indexes.sql   # unicidad de username y email sin distinguir mayúsculas
psql "$DATABASE_URL" -f add-license-user-assignments.sql   # licencias asignadas a un equipo O a una persona (user_id, CHECK)
psql "$DATABASE_URL" -f add-maintenance-workflow.sql   # mantenimiento: estado, inicio, incidente, costo, cancelación, CHECK e índices
psql "$DATABASE_URL" -f add-maintenance-permissions.sql   # permisos maintenance.view y maintenance.delete (y asignaciones de maintenance.manage)
psql "$DATABASE_URL" -f add-sso-auth-source.sql   # alta automática por LoginControl: auth_source, welcome_seen, password_hash NULL en SSO
psql "$DATABASE_URL" -f seed-locations-demo.sql  # OPCIONAL, solo desarrollo: árbol de ejemplo (Edificio B)
psql "$DATABASE_URL" -v hash="$HASH" -f seed-test-users.sql   # OPCIONAL, solo desarrollo: usuarios de prueba RBAC (el hash se pasa por variable, no vive en el repo)
psql "$DATABASE_URL" -v hash="$HASH" -f seed-dev-admin.sql   # OPCIONAL, solo desarrollo: primer ADMIN (admin_local); en producción se usa el CLI tecnm
psql "$DATABASE_URL" -f seed-assistant-demo.sql  # OPCIONAL, solo desarrollo: fabricantes y modelos de ejemplo (asistente IA, carga masiva)
```

| Script | Contenido |
| --- | --- |
| `seed-database.sql` | Catálogos base (activos, ubicaciones, incidentes, mantenimiento, software, procurement) |
| `seed-permissions.sql` | Permisos `<modulo>.<accion>` para RBAC |
| `seed-documents.sql` | Datos de documentos / evidencias |
| `add-procurement-permission.sql` | Permiso de procurement |
| `add-incidents-permissions.sql` | Permisos de incidents |
| `seed-users-view-permission.sql` | Permiso `users.view` (selector de usuarios para asignaciones) |
| `add-auth-sessions.sql` | Tablas `refresh_tokens` (solo hash SHA-256, rotación por familia) y `user_external_logins` (vínculo Entra/Google por `subject`) |
| `add-maintenance-fields.sql` | **OBSOLETO, no ejecutar en instalaciones nuevas.** Columnas `incident_id` y `cost numeric(12,2)` del mantenimiento anterior; lo sustituye `add-maintenance-workflow.sql`, que también corrige una BD donde ya se ejecutó (reutiliza la FK de `incident_id` y el CHECK de `cost`, amplía `cost` a `numeric(14,2)` y rellena el estado de las filas existentes). Se conserva solo como referencia |
| `add-inventory-counts.sql` | Levantamiento físico: `inventory_sessions.location_id`; en `inventory_records` ubicación esperada, revisión y ajuste de conciliación; motivo `AJUSTE_INVENTARIO`; permiso `inventory.manage` (ADMIN, TECNICO) |
| `add-admin-permissions.sql` | Permisos `users.manage` (editar usuarios, rol, estado, contraseña) e `history.view` (bitácora y línea de tiempo), solo ADMIN |
| `add-assistant-permission.sql` | Permiso `assistant.use` (asistente IA de solo lectura) para todos los roles; cada herramienta exige además su propio permiso |
| `add-assistant-ticket-permission.sql` | Permiso `assistant.tickets.propose` (herramienta `proponer_ticket`: borrador que el usuario confirma) para RESPONSABLE_AREA y USUARIO_GENERAL; ADMIN y TECNICO no |
| `restrict-general-user.sql` | USUARIO_GENERAL solo ve lo suyo: quita `assets.view` e `incidents.create` (reporta por ticket; sus equipos en "Mis equipos") |
| `seed-assistant-demo.sql` | OPCIONAL, solo desarrollo: fabricantes y modelos de ejemplo para probar el asistente IA y la carga masiva |
| `seed-dev-admin.sql` | OPCIONAL, solo desarrollo: primer administrador `admin_local` (hash por variable de psql) |
| `add-locations-view-permission.sql` | Permiso `locations.view` (ver ubicaciones sin modificarlas) para ADMIN, TECNICO, RESPONSABLE_AREA y USUARIO_GENERAL |
| `deactivate-system-account.sql` | Deja inactiva la cuenta técnica `system` (firma procesos automáticos; su hash no es bcrypt) |
| `add-logincontrol-provider.sql` | El CHECK de `user_external_logins.provider` acepta `logincontrol` (login central LoginControl; `subject` = UUID del usuario en LoginControl) |
| `add-tickets.sql` | Tablas `ticket_categories` (catálogo + seed), `tickets` y `ticket_comments`; permisos `tickets.create` (todos los roles) y `tickets.manage` (ADMIN, TECNICO); `documents.owner_type` acepta `TICKET` |
| `add-user-permission-grants.sql` | Tabla `user_permission_grants`: permisos extra de un usuario sobre los de su rol, con vencimiento opcional y baja lógica; una delegación vigente por usuario y permiso. No delegables: `users.manage`, `users.register`, `roles.manage` (lo valida la API) |
| `add-users-manage-permission.sql` | Permiso `users.manage` (POST /api/auth/register; asignado a ADMIN) |
| `add-app-users-lower-indexes.sql` | Índices únicos `ux_app_users_username_lower` y `ux_app_users_email_lower` sobre `lower(...)` de `app_users`; no quita los UNIQUE existentes; falla (sin cambios) si ya hay duplicados por mayúsculas |
| `add-maintenance-workflow.sql` | Amplía `maintenance_records`: `status` (PROGRAMADO/EN_CURSO/COMPLETADO/CANCELADO), `started_at`, `incident_id`, `cost`, `status_before_id`/`status_after_id`, `cancelled_at`, `cancellation_reason`; CHECK `ck_maintenance_records_*`, índice único parcial de un solo EN_CURSO por activo e índice por estado y fecha. Rellena las filas antiguas solo la primera vez (un bloque `DO` atómico); no re-escribe estados al repetirlo. Sobre una BD donde ya corrió `add-maintenance-fields.sql`: no crea una segunda FK sobre `incident_id`, amplía `cost` a `numeric(14,2)` renombra su FK y su CHECK a `fk_maintenance_records_incident` y `ck_maintenance_records_cost` (los busca por columna) y crea `ix_maintenance_records_next` si falta (no toca `ix_maintenance_records_asset`) |
| `add-maintenance-permissions.sql` | Permisos `maintenance.view` (ADMIN, TECNICO, RESPONSABLE_AREA) y `maintenance.delete` (ADMIN); asegura `maintenance.manage` para ADMIN y TECNICO |
| `seed-locations-demo.sql` | **Opcional, solo desarrollo:** árbol de ejemplo (Edificio B → Plantas → Laboratorios/Oficinas → Rack); idempotente por `code`, no toca ED-A ni PRUEBA-LAB |
| `seed-test-users.sql` | **Opcional, solo desarrollo:** usuarios `test_responsable` (RESPONSABLE_AREA) y `test_usuario` (USUARIO_GENERAL); idempotente por username; exige `-v hash=...` |

El esquema autoritativo del sistema es `database.sql` en la raíz del repo.
