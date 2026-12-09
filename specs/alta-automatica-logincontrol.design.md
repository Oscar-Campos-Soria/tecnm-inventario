# Diseño — Alta automática por LoginControl

Estado: **implementado**, revisado al pasar a "solo LoginControl". Detalle vigente: `backend/Modules/Auth/specs/auth.spec.md`, secciones
"Roles", "LoginControl" y "Validación de sesión central". Falta probar contra un LoginControl real desplegado.

## Contexto

El inventario entra **solo por LoginControl** (sin contraseña, registro, login directo Google/Microsoft ni
administración de usuarios o roles). Por eso el primer ingreso institucional **crea la cuenta** sola; no hay otro
camino para tener cuenta.

## Quién es el portero (corrección)

La versión anterior de este diseño suponía que LoginControl solo deja pasar a quien el superadmin **asignó** al
módulo. No es así: en LoginControl el acceso a módulos es **opt-out** (`specs/module-access.spec.md` de
TecNM_LoginControl). Un módulo activo con `adminOnly = false` es accesible para **cualquier** usuario autenticado
de LoginControl salvo exclusión explícita del superadmin (`user_modules.is_active = false`); con `adminOnly = true`,
solo para admin/superadmin de LoginControl. El `403` del canje significa "excluido o módulo deshabilitado", no
"no asignado".

Así que el portero real del inventario es local:

1. **`Auth:AllowedEmailDomains`**: solo correos (googleEmail o microsoftEmail) de un dominio institucional
   permitido llegan a tener cuenta.
2. **`Auth:AdminEmails`**: el **único** camino a `ADMIN`. Se recalcula en cada login (sube o baja, auditado).

Crear como `USUARIO_GENERAL` a cualquier cuenta institucional es seguro porque ese rol solo levanta tickets, ve
ubicaciones, usa el asistente y consulta sus propios equipos.

## Flujo

```
LoginControl → /auth/remote-login (ticket → state → code) → canje → user.id, correos, nombre, sesión central
        │
        ▼
¿Dominio del correo en Auth:AllowedEmailDomains?  ── NO → /login?error=central_sin_acceso
        │ SÍ
        ▼
¿Vinculado por UUID, o un único app_user activo con ese correo?
   ├─ SÍ → usar esa cuenta
   └─ NO → crear app_user (sso, sin contraseña) y vincular
        │
        ▼
Rol = ADMIN si algún correo está en Auth:AdminEmails; si no, USUARIO_GENERAL
        │
        ▼
Sesión propia (cookies) ligada a la sesión central → raíz de la SPA
```

Sin pantalla intermedia: la pantalla de bienvenida de primer ingreso y `Auth:LoginControl:StudentEmailPattern` se
eliminaron (alumnos y maestros son el mismo `USUARIO_GENERAL`). La columna `app_users.welcome_seen` queda sin uso.

## Esquema

- `app_users.auth_source` (`'sso'` para toda cuenta) y `password_hash` NULL (`scripts/add-sso-auth-source.sql`,
  CHECK `app_users_auth_source_hash_chk`). `scripts/solo-logincontrol.sql` pasa las cuentas existentes a `sso`.
- `refresh_tokens.central_*` (`scripts/add-central-session.sql`) para `POST /api/modules/validate-session`.

## Decisiones

- **D1** → Solo LoginControl; ya no hay login por contraseña ni federado directo.
- **D2** → Columna `auth_source`; `password_hash` NULL.
- **D3** → ~~Pantalla de bienvenida una sola vez~~: eliminada.
- **D4** → Toda cuenta nueva nace `USUARIO_GENERAL`; `ADMIN` solo por `Auth:AdminEmails`.

## Pruebas

- `CentralLoginTests`: correo nuevo → crea `USUARIO_GENERAL`; correo en `AdminEmails` → `ADMIN`; quitarlo de la
  lista → baja a `USUARIO_GENERAL`; dominio no permitido → `central_sin_acceso`; cuenta inactiva →
  `central_sin_acceso`; dos altas simultáneas → un solo usuario.
- Sin LoginControl real: `Auth:LoginControl:DevStub` (solo Development) simula `/api/modules/*`.

## Dependencias externas

1. LoginControl desplegado con el inventario registrado como módulo (`ModuleId` + `ApiKey`) y la URL base HTTPS
   del sitio dada de alta (LoginControl llama a `<sitio>/auth/remote-login`).
2. `Auth:AllowedEmailDomains` y `Auth:AdminEmails` configurados en producción.
3. Si hace falta cerrar el paso a alguien institucional: exclusión en LoginControl (superadmin).
