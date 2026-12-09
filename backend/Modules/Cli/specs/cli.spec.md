# Spec — Código de acceso a la CLI (Cli)

## Propósito

Un ADMIN genera un código de un solo uso para abrir la CLI `tecnm` (ver `specs/deployment.spec.md`).

## Endpoints (`backend/Modules/Cli/`)

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `POST` | `/api/cli/codes` | `users.view` (solo ADMIN) | Crea el código; responde `{ code, expiresAt }` |

## Reglas

- Código de 8 caracteres sin `0/O/1/I/L`; se muestra una sola vez.
- Vigencia de 5 minutos (`CliService.Lifetime`).
- Solo se guarda el hash (`cli_auth_codes.code_hash`); nunca el código ni su hash en `audit_log`.
- En una transacción (`ITransactionRunner`): fila en `cli_auth_codes` y `audit_log` (INSERT con `UserId` y `ExpiresAt`).
- Sin usuario autenticado → 401.
