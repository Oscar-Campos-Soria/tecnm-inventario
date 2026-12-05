# Spec — Autenticación y Autorización (Auth)

## Propósito

Autenticar usuarios del sistema (JWT) y autorizar cada operación mediante RBAC con permisos granulares (`modulo.accion`).

## Endpoints

| Método | Ruta | Permiso | Descripción |
| --- | --- | --- | --- |
| `POST` | `/api/auth/login` | público | Valida credenciales, pone cookies de sesión y devuelve el perfil |
| `POST` | `/api/auth/refresh` | público (cookie `tecnm_rt`) | Rota el refresh token y renueva el JWT |
| `POST` | `/api/auth/logout` | público | Revoca el refresh token y borra cookies (idempotente) |
| `GET` | `/api/auth/me` | autenticado | Perfil y **permisos efectivos** del rol |
| `GET` | `/api/auth/providers` | público | Proveedores federados configurados y `centralLoginUrl` (portal de LoginControl o null) |
| `GET` | `/api/auth/external/{microsoft\|google}?returnUrl=` | público | Inicia el challenge OIDC |
| `GET` | `/api/auth/external/callback` | público | Vincula identidad, abre sesión y redirige a la SPA |
| `GET` | `/api/auth/central?ticket=` / `?code=&state=` | público (límite de login) | Receptor de LoginControl (ver abajo); siempre redirige |
| `POST` | `/api/auth/register` | rol `ADMIN` | Crea un usuario con hash BCrypt |

## Sesión por cookies

| Cookie | Contenido | Flags | Vida |
| --- | --- | --- | --- |
| `tecnm_at` | JWT de acceso (solo rol) | HttpOnly, SameSite=Lax, Path=/api | `Jwt:ExpirationMinutes` (15) |
| `tecnm_rt` | Refresh opaco (en BD solo SHA-256) | HttpOnly, SameSite=Strict, Path=/api/auth | `Auth:RefreshTokenDays` (7) |
| `tecnm_csrf` | Token CSRF double-submit | legible por JS, SameSite=Strict | igual que refresh |

- `Secure` en todas salvo `Auth:CookieSecure=false` (solo Development sobre HTTP).
- JwtBearer lee el token de la cookie; el header `Authorization: Bearer` sigue valiendo (curl/tests).
- `CsrfMiddleware`: POST/PUT/PATCH/DELETE autenticados por cookie exigen `X-CSRF-Token` = cookie `tecnm_csrf` (403 si no).
- Rotación: cada refresh revoca el anterior (`replaced_by_id`). Reusar un token revocado fuera de 30 s de gracia revoca toda la familia.
- SPA y API en el mismo origen (proxy de Vite en desarrollo, reverse proxy en producción); sin CORS.

## Login federado (Microsoft Entra / Google)

- OIDC (`Microsoft.AspNetCore.Authentication.OpenIdConnect`), code + PKCE, `response_mode=query`. Un proveedor sin `ClientId` no se registra.
- **Sin auto-alta**: el primer login vincula por email verificado con un `app_users` activo (INSERT auditado en `user_external_logins`); los siguientes, por `oid` (Entra) o `sub` (Google).
- Entra restringido al tenant (`Auth:Entra:TenantId`); Google al dominio `Auth:Google:HostedDomain` (claim `hd`, validado en servidor).
- Errores → `/login?error=sin_cuenta|dominio_no_permitido|cuenta_inactiva|federado_fallido`.
- Secrets (user-secrets): `Auth:Entra:{TenantId,ClientId,ClientSecret}`, `Auth:Google:{ClientId,ClientSecret,HostedDomain}`.
- Redirect URIs a registrar: `{origen SPA}/api/auth/signin-microsoft` y `{origen SPA}/api/auth/signin-google` (desarrollo: `http://localhost:5173/...`).

## LoginControl (login central TecNM)

El inventario es un **módulo receptor** de LoginControl (contrato `specs/module-access.spec.md` de
RubenTecNM/TecNM_LoginControl y su guía "Requisitos de integración con LoginControl", entregada por el equipo de
LoginControl). El login propio (contraseña y Google/Microsoft directo) se conserva como respaldo.

- Configuración `Auth:LoginControl` (`BaseUrl`, `ModuleId`, `ApiKey`); `ApiKey` solo en user-secrets o
  variables (`LOGINCONTROL_*` en `database/.env.prod`). Vacío = deshabilitado → `/login?error=central_no_configurado`.
- URL a registrar en LoginControl: `https://<host>:6011/api/auth/central` (`CentralLoginHandler`).
- Paso 1 (`ticket`, 64 hex): genera `state` (32 bytes base64url), lo guarda en la cookie `tecnm_lc_state`
  (HttpOnly, Secure, SameSite=Lax, path `/api/auth/central`, 2 min como el `Max-Age=120` de la guía) y redirige a
  `{BaseUrl}/api/modules/authorize?ticket=&state=`. `Referrer-Policy: no-referrer` en ambos pasos.
- Paso 2 (`code` 64 hex + `state`): borra la cookie **antes** de canjear y compara en tiempo constante; sin
  coincidencia no canjea. Canje `POST {BaseUrl}/api/modules/exchange` con `Authorization: Bearer ApiKey` y
  `{moduleId, code}` con `Accept: application/json` (10 s). `403` del canje (módulo deshabilitado o sin asignación
  vigente) → `/login?error=central_sin_acceso`; cualquier otro error (400/401/409, red, timeout) →
  `/login?error=central_fallido` ("vuelve a abrir el inventario desde tu panel"), sin detalles.
- Vínculo: `user_external_logins` con `provider = 'logincontrol'` y `subject` = UUID de LoginControl
  (`scripts/add-logincontrol-provider.sql`). Sin vínculo, se liga **una vez** por correo (googleEmail o
  microsoftEmail, sin distinguir mayúsculas) si coincide con **exactamente un** usuario activo, su dominio está en
  `Auth:AllowedEmailDomains` (sin dominios nadie se liga por correo) y su rol es `USUARIO_GENERAL`; el vínculo se
  audita (INSERT). Una cuenta con rol mayor (ADMIN, TECNICO, RESPONSABLE_AREA) **nunca** se liga por correo: la
  vincula un administrador a mano. Correo **ambiguo** (dos cuentas), dominio no permitido, rol mayor, usuario
  inactivo o cuenta ya ligada a otra identidad → `/login?error=central_sin_acceso` (la misma respuesta que "sin
  cuenta": no revela que la cuenta existe).
- **Alta automática** (`scripts/add-sso-auth-source.sql`, `specs/alta-automatica-logincontrol.design.md`): si el
  correo no coincide con ninguna cuenta y `Auth:LoginControl:AutoProvision` (por omisión `false`; encenderla exige `Auth:AllowedEmailDomains`
  fuera de Development) está activa, se **crea** como
  `USUARIO_GENERAL` (`auth_source='sso'`, sin contraseña), solo si el dominio está en `Auth:AllowedEmailDomains`;
  se auditan los dos INSERT (cuenta y vínculo). El rol alto **nunca** sale de aquí; lo asigna un ADMIN. Es seguro
  porque el canje ya devolvió `403` a quien no está asignado al módulo. `welcome_seen` se pone en `false` salvo que
  el correo cumpla `Auth:LoginControl:StudentEmailPattern` (alumno): el patrón decide **solo** la pantalla
  informativa de primer ingreso, nunca el rol. La SPA la muestra una vez y la cierra con `POST /api/auth/welcome-seen`.
  Las cuentas `sso` no inician por contraseña (LoginHandler ya las rechaza) y no se les puede fijar una
  (ChangePassword/ResetUserPassword las rechazan). El `username` es la parte local del correo y cumple las reglas
  del alta manual (`^[a-z0-9._-]+$`, máximo `DbFieldLengths.Users.Username`); si no, o si el sufijo de desempate
  la excede, se rechaza sin crear nada (no se limpia ni se recorta). Una cuenta inactiva o borrada con ese correo o con el usuario
  derivado bloquea el alta (la reactiva un ADMIN). Si dos altas compiten (23505), la transacción se revierte y la
  respuesta es el mismo rechazo genérico.
- Arranque (fuera de Development, `SecurityStartupValidator`): con `Auth:LoginControl:BaseUrl` definido exige
  `https`, `ModuleId` y `ApiKey`. El cliente HTTP del canje no sigue redirecciones.
- Éxito: sesión propia con `IAuthSessionIssuer` (mismas cookies) y redirección a la raíz de la SPA.
- Pruebas: `CentralLoginTests` (state distinto, ligado existente, correo único con auditoría, correo ambiguo,
  canje rechazado, alta de alumno sin pantalla, alta de profesor con pantalla, alta apagada, dominio no
  institucional). Pendiente: probar contra un LoginControl real con el módulo registrado.

## Reglas de negocio

- Contraseñas hasheadas con **BCrypt** (`PasswordHash` en `app_user`); utilidad `backend/tools/PasswordHasher` para sembrar usuarios.
- JWT simétrico: `Jwt:Secret`, `Jwt:Issuer`, `Jwt:Audience` en **user-secrets** (nunca en appsettings). `ClockSkew` de 1 minuto; claims no se mapean automáticamente (`MapInboundClaims = false`).
- `app_user.status` controla habilitación de cuenta.
- Todo el API exige autenticación por defecto (`FallbackPolicy`); solo `login` es `[AllowAnonymous]`.
- Autorización por **políticas dinámicas** resueltas desde `permission.code` (ej. `assets.view`), no por roles hardcodeados — excepción: `register` exige rol `ADMIN`.

## Datos

- `app_users` (user_id, username, email, password_hash, first_name, last_name, role_id, status, auditoría + soft-delete)
- `refresh_tokens`, `user_external_logins` (`scripts/add-auth-sessions.sql`)
- `role` (role_id, code, name) ↔ `permission` (permission_id, code) vía tabla n:m
- `audit_log` registra acciones relevantes (inmutable)

## Criterios de aceptación

- [x] Login con credenciales válidas devuelve token JWT
- [x] Login inválido rechaza sin filtrar información
- [x] Register solo con rol ADMIN; contraseña hasheada
- [x] Endpoint protegido sin token → 401; con token sin permiso → 403
- [x] Permisos editables en caliente (asignación a roles sin redeploy)
- [x] Token en cookie HttpOnly; nunca en localStorage ni en el cuerpo de la respuesta
- [x] Refresh rotativo con detección de reutilización
- [x] CSRF double-submit en escrituras con cookie
- [x] `GET /me` con permisos efectivos; la UI filtra por permiso
- [ ] Login federado probado contra app registrations reales de Entra y Google
- [x] Receptor de LoginControl (state, canje, vínculo por UUID o correo único, sin altas)
- [ ] LoginControl probado con el módulo registrado en una instancia real

## Implementación

- Feature: `backend/Features/Auth/` (Login, Refresh, Logout, GetMe, GetProviders, ExternalLogin, Register; `Shared/AuthSessionIssuer`)
- Cross-cutting: `Common/Security/{AuthCookieWriter,AuthOptions}`, `Common/Middleware/CsrfMiddleware`, `Common/Security/JwtTokenGenerator`, `Common/Authorization/PermissionPolicyProvider`, `Common/Authorization/RolePermissionService`
