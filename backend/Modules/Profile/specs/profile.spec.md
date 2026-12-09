# Spec — Perfil propio (Profile)

## Propósito

Datos de la cuenta que inició sesión, de solo lectura.

## Endpoints (`backend/Modules/Profile/`)

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `GET` | `/api/auth/profile` | autenticado | `{ userId, username, email, firstName, lastName, roleName }` |

## Reglas

- Sin permiso específico: basta con la sesión.
- Usuario inexistente o borrado → 404; sin sesión → 401.
- Las cuentas se crean y actualizan solas al entrar por LoginControl (ver `Modules/Auth/specs/auth.spec.md`).
