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
| `GET` | `/api/users/directory?q=` | `assets.update` | Busca personas en LoginControl (alta previa al primer login). `q` recortado, mínimo 3 caracteres (400). Con `@` busca por correo; sin espacios y con dígito, por matrícula; si no, por nombre completo (minúsculas, sin espacios). 404 de LoginControl = lista vacía. Solo personas con correo de `Auth:AllowedEmailDomains`. Responde `[{ centralUserId, fullName, email, enrollmentNumber?, career?, semester?, localUserId? }]`; `career` sale de `student.careerName` de LoginControl; `localUserId` = cuenta ya ligada o, sin vínculo, la activa con ese correo. LoginControl caído, timeout, 5xx, 401/403 o sin configurar = 503 "No se pudo consultar LoginControl. Inténtalo más tarde." |
| `POST` | `/api/users/directory/{centralUserId}/import` | `assets.update` | Alta explícita e idempotente de esa persona. Responde `{ userId, fullName, email, created }` |

## Reglas de negocio

- El usuario firma `created_by` / `updated_by` / `performed_by` en todo el sistema; por eso nunca se borra.
- Quién entra lo decide LoginControl (dominios permitidos y exclusiones); quién es ADMIN, `Auth:AdminEmails`.
- El alta previa por un administrador (directorio de LoginControl) está en "Alta previa desde LoginControl".

## Alta previa desde LoginControl

Un ADMIN (permiso `assets.update`) puede buscar a una persona y darla de alta antes de su primer login para asignarle un activo.
El backend consulta la API de usuarios de LoginControl (servidor a servidor: `Authorization: Bearer <ApiKey>` y `X-Module-Id`,
mismas credenciales `Auth:LoginControl` del canje; cliente `LoginControlDirectoryClient`, timeout 5 s, `GET /api/modules/users/{id}`,
`/by-email`, `/by-enrollment/{matrícula}` y `/api/modules/users?fullName=`).

Importar (`POST /api/users/directory/{centralUserId}/import`), todo en una transacción con auditoría INSERT:

1. Si ya existe el vínculo `user_external_logins` (`logincontrol`, subject = id central): responde esa cuenta con `created=false`.
2. Si no, vuelve a pedir la persona a LoginControl por id (nunca se confía en el cliente): 404 = "La persona no existe en LoginControl.".
3. Sin correo de un dominio permitido: regla de negocio (400).
4. Cuenta local activa con ese correo: si ya tiene otro vínculo LoginControl o hay más de una candidata, regla de negocio (400); si no, se liga (`created=false`).
5. Si no hay cuenta: se crea igual que el alta automática del login (`CentralAccounts.CreateAsync`: `auth_source` `sso`, sin contraseña, `USUARIO_GENERAL`, activa) más su vínculo (`created=true`). No depende de `Auth:AutoProvision`.

Una carrera con los índices únicos responde 409; al reintentar ya existe el vínculo. El rol se sigue fijando en cada login según `Auth:AdminEmails`.

## Implementación

- Módulo: `backend/Modules/Users/`
