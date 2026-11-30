# Spec — Usuarios (Users)

## Propósito

Administración de usuarios del sistema (alta, edición, habilitación/inhabilitación) con asignación de rol.

## Modelo

`app_users`: user_id, username (único), email (único), password_hash, first_name, last_name, role_id, status (`activo`/`inactivo`/`suspendido`), version, auditoría + soft-delete.

## Endpoints

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `GET` | `/api/users?search=&roles=ADMIN,TECNICO` | `users.view` | Selector: solo activos, máx. 50 |
| `GET` | `/api/users/manage?search=&role=&status=` | `users.manage` | Lista paginada de administración (todos los estados) |
| `POST` | `/api/auth/register` | rol ADMIN | Alta con contraseña inicial |
| `PUT` | `/api/users/{id}?expectedVersion=` | `users.manage` | Correo, nombre, apellido, rol |
| `PATCH` | `/api/users/{id}/status?expectedVersion=` | `users.manage` | activo / inactivo / suspendido |
| `PUT` | `/api/users/{id}/password?expectedVersion=` | `users.manage` | Contraseña nueva fijada por el admin |
| `GET` | `/api/users/{id}/permission-grants` | `users.manage` | Permisos del rol, delegaciones (vigentes y vencidas) y lo que aún se puede delegar |
| `POST` | `/api/users/{id}/permission-grants` | `users.manage` | Delega un permiso (`permissionCode`, `expiresAt?`, `notes?`) |
| `DELETE` | `/api/users/{id}/permission-grants/{grantId}?expectedVersion=` | `users.manage` | Retira la delegación (baja lógica) |

## Reglas de negocio

- Creación y restablecimiento de contraseña con hash BCrypt.
- Deshabilitar (`status`) revoca accesos sin borrar el historial de auditoría del usuario:
  se revocan sus refresh tokens vigentes (el access token vive hasta su expiración corta).
- Cambiar el rol o la contraseña también revoca sus sesiones.
- Anti-bloqueo (400): nadie se desactiva ni se quita el rol ADMIN a sí mismo; siempre queda
  al menos un ADMIN activo.
- Regla 15: sin cambios reales no se audita; `expectedVersion` vieja -> 409.
- Regla 16: los snapshots de `audit_log` nunca llevan `password_hash` (solo `PasswordChanged: true`).
- Permiso `users.manage` (solo ADMIN): `scripts/add-admin-permissions.sql`.
- El usuario es quien firma `created_by` / `updated_by` / `performed_by` en todo el sistema.

## Delegación de permisos

- `user_permission_grants` (`scripts/add-user-permission-grants.sql`): permisos extra de una persona sobre los de
  su rol, con vencimiento opcional (`expires_at`) y nota. Una delegación por usuario y permiso (índice único parcial).
- Permiso efectivo = rol + delegaciones no borradas y no vencidas (`IRolePermissionService.UserHasPermissionAsync`,
  caché de 5 min por usuario que se limpia al confirmar la transacción). Lo usan las políticas `[Authorize]` y los
  handlers que validan a otra persona (técnico asignado a ticket o incidente, mantenimiento).
- No delegables (400 y también ignorados al resolver si alguien los inserta a mano): `users.manage`,
  `users.register`, `roles.manage` (`DelegablePermissions`).
- 400 si el rol ya incluye el permiso o si ya está delegado (aunque haya vencido: se retira y se vuelve a dar).
- Auditoría: INSERT al delegar y DELETE (soft delete) al retirar, en `user_permission_grants`.
- El perfil de sesión (`/api/auth/...`) suma las delegaciones: el menú las refleja al iniciar o renovar sesión.

## Criterios de aceptación

- [x] Alta, edición, rol, estado y contraseña desde `/users` (solo ADMIN)
- [x] Protecciones anti-bloqueo y cierre de sesiones (pruebas: `UserAdministrationTests`)
- [ ] Perfil y cambio de contraseña propio (backlog)
- [x] Delegar y retirar permisos por persona, con vencimiento opcional (pruebas: `PermissionGrantsTests`)
- [ ] El selector de técnicos (`GET /api/users?roles=`) aún filtra por rol: no lista a quien tiene `tickets.manage` delegado

## Implementación

- Feature: `backend/Features/Users/`
- Módulo frontend: `frontend/src/modules/users/`
