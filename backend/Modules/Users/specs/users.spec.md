# Spec — Usuarios (Users)

## Propósito

Las cuentas se crean y actualizan solas al entrar por LoginControl (`backend/Modules/Auth/specs/auth.spec.md`). No hay
administración de usuarios en el inventario: sin alta manual, sin edición, sin cambio de rol, sin contraseñas y
sin permisos por persona. Lo único que queda es el **selector** de usuarios para asignar (equipos, licencias,
tickets, incidentes, mantenimientos).

## Modelo

`app_users`: user_id, username (único), email (único), first_name, last_name, role_id, status
(`activo`/`inactivo`/`suspendido`), `auth_source` (siempre `'sso'`), version, auditoría + soft-delete.
`password_hash` (siempre NULL), `welcome_seen` y la tabla `user_permission_grants` quedan sin uso
(`scripts/solo-logincontrol.sql`).

## Roles

| Rol | Quién | Permisos |
| --- | --- | --- |
| `ADMIN` | Correo en `Auth:AdminEmails` (se recalcula en cada login) | Todos |
| `USUARIO_GENERAL` | Cualquier otra cuenta institucional (alumnos y maestros) | `tickets.create`, `locations.view`, `assistant.use`, `assistant.tickets.propose` |

No hay pantalla de roles: la matriz la fija `scripts/solo-logincontrol.sql`, el último script de
`scripts/README.md` (también en instalaciones nuevas).

## Endpoints

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `GET` | `/api/users?search=&permission=` | `users.view` (solo ADMIN) | Selector: solo activos, máx. 50; `permission` filtra a quien lo tiene (p. ej. `tickets.manage` para asignar) |

## Reglas de negocio

- El usuario firma `created_by` / `updated_by` / `performed_by` en todo el sistema; por eso nunca se borra.
- Quién entra lo decide LoginControl (dominios permitidos y exclusiones); quién es ADMIN, `Auth:AdminEmails`.

## Implementación

- Módulo: `backend/Modules/Users/`
