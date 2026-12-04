# Diseño — Alta automática por LoginControl (propuesta)

Estado: **implementado** (decisiones D1–D4 abajo). Falta solo probar contra un LoginControl real desplegado.

> **Enmienda de la revisión (C2), prevalece sobre lo de abajo:**
> - El alta automática está **apagada por omisión** (`AutoProvision=false`); encenderla exige
>   `Auth:AllowedEmailDomains` fuera de Development.
> - El vínculo por correo solo aplica a cuentas `USUARIO_GENERAL` de un dominio permitido. ADMIN, TECNICO y
>   RESPONSABLE_AREA **no** entran por coincidencia de correo: los vincula un administrador a mano. La respuesta es
>   el mismo `central_sin_acceso` que "sin cuenta".
> - Una cuenta inactiva o borrada con ese correo o usuario bloquea el alta. La carrera (23505) no reintenta ni
>   liga: revierte la transacción y responde `central_sin_acceso`; el siguiente intento ya encuentra la cuenta.
> - Detalle vigente: `specs/auth.spec.md`, sección "LoginControl".

## Contexto

La integración con LoginControl **ya existe y está probada** (`specs/auth.spec.md`, sección
"LoginControl"; `CentralLoginHandler`; `CentralLoginTests`). El receptor `/api/auth/central`, el
`state`, el canje `POST /api/modules/exchange` y el vínculo por correo funcionan.

La regla actual es **"Nunca crea usuarios"**: si el correo que devuelve LoginControl
(`googleEmail`/`microsoftEmail`) no coincide con **exactamente un** `app_users` activo, redirige a
`/login?error=central_sin_acceso`.

Lo que se pide es que el **primer login institucional cree la cuenta solo**, como `USUARIO_GENERAL`,
y que un profesor/personal vea una pantalla informativa antes de entrar. Es decir: **voltear esa
única regla** y añadir una pantalla en el frontend. Nada más del flujo cambia.

## Por qué el alta automática es segura aquí

LoginControl ya es el portero: el canje devuelve `403` si el usuario no está asignado al módulo
("sin asignación vigente"). O sea, **solo llega a esta parte quien el superadmin de LoginControl ya
autorizó** para el inventario. Crearlo como `USUARIO_GENERAL` no regala nada: solo levanta tickets y
ve lo suyo. Los roles con poder (ADMIN, TÉCNICO, RESPONSABLE_AREA) **nunca** salen de aquí; los sigue
asignando un ADMIN a mano, como hoy.

## Flujo

```
Login por LoginControl (Microsoft/Google institucional) → canje → correo + nombre
        │
        ▼
¿El correo ya está vinculado o coincide con un app_user activo?
        │
   ┌────┴─────────────────────┐
  SÍ                          NO (nuevo)
   │                           │
   ▼                           ▼
Entra a su rol          Crear app_user USUARIO_GENERAL (sso, sin contraseña)
(incl. ADMIN/TÉCNICO,   vincular identidad, abrir sesión
 ya asignado antes)            │
                               ▼
                        ¿El correo es patrón alumno (i + 8 dígitos)?
                               │
                        ┌──────┴───────┐
                       SÍ              NO (profesor/personal)
                        │               │
                        ▼               ▼
                  Entra directo   PANTALLA INTERMEDIA (informativa, 1a vez):
                  a la SPA        "Estás por entrar a TecNM Tickets"
                                   - "Voy a levantar un ticket" → entra (USUARIO_GENERAL)
                                   - "Debería tener más acceso" → mensaje:
                                     "Comunícate con el departamento para tu cambio de rol"
                                     (entra igual como USUARIO_GENERAL)
```

Clave: la pantalla intermedia es **solo informativa**. Ambas opciones terminan en `USUARIO_GENERAL`.
No decide el rol; el rol ya es `USUARIO_GENERAL` por ser cuenta nueva. El patrón del correo solo
decide **si se muestra la pantalla** (alumno la salta; profesor la ve).

## Cambios — backend (mínimos)

1. **`CentralLoginHandler`**: cuando no hay usuario que ligar (hoy = error), en vez de
   `central_sin_acceso`, **crear** el `app_users`:
   - `role_id` = `USUARIO_GENERAL` (4), `status` = activo.
   - `email` = correo normalizado de LoginControl; `username` = parte local del correo (con sufijo si
     choca, por el índice `ux_app_users_username_lower`).
   - `first_name`/`last_name` = `firstNames` / `paternalLastName` de LoginControl.
   - Sin contraseña utilizable (ver cambio de esquema).
   - Vincular `user_external_logins` (`provider='logincontrol'`, `subject`=UUID) y auditar el INSERT.
   - Condición de carrera (dos logins a la vez del mismo correo): crear con transacción + reintento
     por el índice único de correo; si ya existe, ligar al existente.
2. **El error `central_sin_acceso`** queda solo para cuenta inactiva o correo ya ligado a otra
   identidad (casos que sí deben fallar). "Ninguna coincidencia" deja de ser error.
3. **Alcance**: este alta automática aplica **solo al camino LoginControl** (`/api/auth/central`),
   porque es el único con portero externo. El login directo Microsoft/Google y el de contraseña
   **se quedan como están** ("sin auto-alta"). Decisión abierta D1.

## Cambios — esquema

`app_users.password_hash` es `NOT NULL`. Un usuario de SSO no tiene contraseña. Opción propuesta
(la más pequeña):

- Añadir `auth_source` (`'password'` | `'sso'`, default `'password'`) y permitir
  `password_hash NULL` cuando `auth_source='sso'` (CHECK: password → hash no nulo; sso → hash nulo).
- El login por contraseña rechaza `auth_source='sso'` (no tiene hash; mismo mensaje que credenciales
  inválidas, sin revelar que la cuenta es SSO).
- Script idempotente `scripts/add-sso-auth-source.sql`.

Alternativa sin esquema: guardar un hash centinela imposible de igualar. Más feo (un login por
contraseña gastaría un bcrypt en vano) pero cero migración. Decisión abierta D2.

## Cambios — frontend

- **Pantalla intermedia** nueva, informativa, mostrada en el primer login cuando el correo **no** es
  patrón alumno. Dos botones: "Voy a levantar un ticket" (continúa) y "Debería tener más acceso"
  (muestra el mensaje de contactar al departamento y deja continuar). Se marca como vista con la
  bandera `app_users.welcome_seen` (D3) para no repetirla.
- El alumno nunca la ve: entra directo.

## Configuración

- `Auth:LoginControl:StudentEmailPattern` = regex del correo de alumno. Valor inicial propuesto:
  `^i\d{8}@monclova\.tecnm\.mx$` (de los ejemplos reales). Configurable por si cambia o hay varios
  dominios. **Pendiente de verificar** contra la lista real de alumnos.

## Qué NO cambia

- Los 4 roles y su RBAC.
- El login por contraseña y el federado directo.
- Toda la seguridad del receptor (`state`, `Referrer-Policy`, HTTPS, no abrir sesión ante error).
- El que un ADMIN asigne roles altos a mano.

## Decisiones (cerradas)

- **D1** → **Solo LoginControl**. El login directo Microsoft/Google y el de contraseña siguen "sin
  auto-alta".
- **D2** → **Columna `auth_source`** (`'password'`|`'sso'`), `password_hash` NULL permitido en SSO.
- **D3** → **Una sola vez**: la pantalla intermedia se marca como vista (bandera `welcome_seen` en
  `app_users`).
- **D4** → **Entra como `USUARIO_GENERAL`**: el profesor que elige "debería tener más acceso" entra
  igual y lee el mensaje de contactar al departamento.

## Pruebas

- Unitarias (ampliar `CentralLoginTests`): correo nuevo alumno → crea `USUARIO_GENERAL` sin pantalla;
  correo nuevo profesor → crea `USUARIO_GENERAL` + marca pantalla; correo ya ligado → entra sin
  crear; correo de cuenta inactiva → `central_sin_acceso`; dos altas simultáneas del mismo correo →
  un solo usuario.
- Sin LoginControl real: un **stub** del endpoint `/api/modules/exchange` que devuelva el `user` de
  prueba, para desarrollar y probar el flujo completo en local.

## Dependencias externas (para producción de verdad)

1. LoginControl **desplegado** por la escuela, con el inventario **registrado como módulo**
   (`ModuleId` + `ApiKey`) y la URL `https://<host>:6011/api/auth/central` dada de alta.
2. El superadmin de LoginControl **asigna** a los usuarios al módulo (si no, `403`).
3. Verificar el **patrón real** del correo de alumno.

Sin esos 3, se puede construir y probar contra el stub, pero no entrar con cuentas reales.
