# Spec — Despliegue (sistema interno)

## Arquitectura

| Puerto | Servicio | Contenido |
| --- | --- | --- |
| `6010` | `web` (nginx, HTTPS) | Pantallas (SPA compilada). Toda ruta sin archivo devuelve `index.html` |
| `6011` | `web` (nginx, HTTPS) | Proxy a `api:8080`. Reemplaza `X-Forwarded-For` con la IP real |
| — | `api` (.NET) | Sin puerto publicado. Redes `front` (172.30.10.0/24) y `back` |
| — | `db` (PostgreSQL 18) | Sin puerto publicado. Solo red `back` (`internal`: sin salida a internet) |

Archivos: `database/docker-compose.prod.yml`, `database/.env.prod` (no se versiona; plantilla
`database/env.prod.example`), `database/certs/server.{crt,key}` (no se versiona),
`backend/Dockerfile`, `frontend/Dockerfile`, `frontend/nginx/default.conf.template`.

## Reglas

- Pantallas y API en orígenes distintos: la SPA se compila con `VITE_API_BASE_URL=https://<host>:6011`
  y la API acepta CORS con credenciales solo de `Cors:AllowedOrigins` (`https://<host>:6010`).
  Expone `Content-Disposition` para el nombre de las descargas.
- Cookies `Secure`; mismo host en ambos puertos = mismo sitio, así que `SameSite` y el CSRF de doble
  envío funcionan igual que en desarrollo.
- `ForwardedHeaders:KnownNetworks`: solo se cree el `X-Forwarded-For` que llega de la red de nginx.
  El límite de login (10/min) cuenta por la IP real y no se puede falsear con la cabecera.
- `GET /api/health` (anónimo): `{status, database}`; 503 si la BD no responde. Sin datos del inventario.
- `api` corre como usuario `app`, sistema de archivos de solo lectura (escribe en `/data/documents` y `/tmp`).
- La imagen de `api` instala fuentes (DejaVu) para QuestPDF.
- nginx: CSP, `X-Frame-Options DENY`, `nosniff`, `Referrer-Policy`. Sin HSTS mientras el certificado
  sea de la CA propia (un equipo sin el certificado raíz no podría ni aceptar la advertencia).
- Los archivos compilados van en `/static/` (`build.assetsDir`): `/assets/:id` es ruta de la SPA.

## Inicialización de la BD

`database.sql` y luego los scripts de `scripts/README.md` en su orden, sin los marcados como
"solo desarrollo". (Lo automatiza el CLI `tecnm`, bloque 3.)

## Verificación (local, 2026-11-09)

- [x] `/api/health` 200; `/`, `/assets/3`, `/tickets/5` devuelven `index.html`; `/static/*` con caché inmutable
- [x] Cabeceras de seguridad presentes; preflight de otro origen sin `Access-Control-Allow-Origin`
- [x] Login entre 6010 y 6011: cookies `secure`; POST sin CSRF 403, con CSRF 201
- [x] PDF generado en Linux (fuentes) con `Content-Disposition` expuesto
- [x] 12 logins con `X-Forwarded-For` falsos: 429 al 10.º (la cabecera del cliente se ignora)
- [x] `api:8080` y `db:5432` sin publicar; `db` sin salida a internet; `/app` de solo lectura
- [x] CLI `tecnm`: instalación desde cero, respaldo, restauración, actualización, certificado y sandbox (ver abajo)

## CLI `tecnm` (`backend/tools/TecnmCli`)

Dos modos con la misma lógica (`Deployment`): ninguna operación pregunta nada; el menú (`Menu.cs`) pide los datos y
confirma, el modo directo (`Commands.cs`) los toma de las opciones. Un requisito que falta corta con
`CliException` (código estable + pista); una operación que falla devuelve `false`.

- **Interactivo:** `tecnm` o `tecnm menu`. Dashboard con el estado real (se vuelve a consultar cada 8 s; mientras no hay
  respuesta dice "consultando"), opciones por sección, descripción y comando directo de la elegida. Flechas ↑↓ + Enter,
  atajo por tecla, Esc regresa. Lo que interrumpe el servicio o borra datos pide confirmación, con "No" por omisión.
  Ctrl+C durante una operación la cancela y regresa al menú; un segundo Ctrl+C cierra. Sin terminal (stdin redirigido)
  lista las opciones y lee la tecla como texto.
- **Directo:** `tecnm <comando> [opciones]`, sin preguntas. `--json`: nada en pantalla mientras trabaja (la salida
  de docker va a `messages`) y un solo objeto al final:
  `{"command","ok","exitCode","data","messages":[{"level","text"}],"error":{"code","message","hint"}|null}`.

### Interfaz (`Tui/`)

Las operaciones (`Deployment*`, `Sandbox*`) solo conocen la fachada `Ui`; nada de `Tui/` ejecuta operaciones. Cada vista es
una función (datos, tamaño, tiempo) → líneas: se prueba sin terminal (`CliScreenTests`).

| Archivo | Qué hace |
| --- | --- |
| `Theme` · `Lines` | Paleta por significado (no por color) · texto, paneles y columnas |
| `Terminal` | Pantalla completa: escribe solo las líneas que cambian y lee el teclado en el mismo hilo |
| `MenuView` · `NavigationMenu` (`MenuSection`) · `FooterNavigation` | Composición según el tamaño · lista por secciones con desplazamiento · teclas |
| `AppHeader` · `StatusDashboard` (`StatusMonitor`) · `StatusIndicator` | Identidad y versión · estado y su consulta en segundo plano · símbolo de cada estado |
| `LogViewer` · `BackupDashboard` | Logs en vivo, estado, documentación y comandos · resumen y lista de respaldos |
| `ProgressDisplay` · `NotificationService` · `AnimationService` · `SplashScreen` | Spinner, espera y barra · avisos y resultado · animaciones en función del tiempo · inicio |
| `OperationScope` | Cancelación con Ctrl+C |

- Dependencia: **Spectre.Console** (MIT): colores RGB (los baja solo a 256, 16 o ninguno), spinner y barra de progreso.
- `TECNM_NO_ANIM=1` apaga las animaciones; `NO_COLOR=1`, los colores.
- La versión del encabezado es `<Version>` de `TecnmCli.csproj`.

| Código de salida | Significado | `error.code` |
| --- | --- | --- |
| 0 | Bien | — |
| 1 | La operación falló (o `status`: no responde) | `OPERATION_FAILED`, `UNHEALTHY`, `NO_CERTIFICATE`, `AI_UNHEALTHY` |
| 2 | Uso incorrecto: comando, opción o dato inválido o faltante | `USAGE`, `BACKUP_NOT_FOUND` |
| 3 | Operación que reemplaza datos o reinicia sin `--yes` | `CONFIRMATION_REQUIRED` |
| 4 | Falta un requisito | `DOCKER_UNAVAILABLE`, `NOT_INSTALLED`, `ENV_INVALID`, `DATABASE_EXISTS` (hay una base de otra instalación y falta su `.env.prod`), `ROOT_NOT_FOUND`, `CLI_NOT_PUBLISHED` |

| Menú | Comando directo | Qué hace |
| --- | --- | --- |
| 1 · 2 · 3 | `start` · `stop` · `restart` | `docker compose up -d` / `stop` / `restart` y espera `/api/health` |
| 4 | `status` · `logs [--tail N]` | Contenedores (`compose ps --format json`), salud, URL, certificado, último respaldo, IA; logs de api y web |
| 9 | `install [--host IP] [--admin-emails A,B] [--domains D]` | Crea `database/.env.prod` con secretos aleatorios (no los muestra; host por omisión: la IP detectada) y los correos ADMIN (`ADMIN_EMAILS`) y dominios de correo permitidos (`ALLOWED_EMAIL_DOMAINS`). Los accesos son opcionales al instalar y nadie los pregunta: sin ellos quedan los dos dominios institucionales, y al terminar (y en cada `start`) se avisa lo que falte; si se indican, se validan. Emite la CA propia y el certificado, levanta los contenedores y aplica `database.sql` + scripts del README (sin los de desarrollo). Todos entran por LoginControl: no se crean usuarios ni contraseñas. Con `.env.prod` ya creado, el menú avisa, pide confirmación y respalda antes; si no hay respaldo posible (instalación a medias) vuelve a preguntar |
| 5 | `update --yes` | Se niega (`ACCESS_INVALID` / `ENV_INVALID`) si faltan `ADMIN_EMAILS`, `ALLOWED_EMAIL_DOMAINS` o `LOGINCONTROL_*` (https, no localhost): sin ellos nadie podría entrar. Respaldo, `docker compose build`, base de datos, scripts otra vez (idempotentes) con la API detenida, y solo entonces `up -d` con la API nueva; si un script falla vuelve a encender la anterior. Espera `/api/health`. Hacer `git pull` antes |
| 6 | `backup [--tipo completo\|diferencial]` · `backup list` | `pg_dump -Fc` (siempre completo) + documentos en `database/backups/` (no se versiona): completo `tecnm-docs-FECHA.tar.gz` o diferencial `tecnm-docsdif-FECHA-desde-BASE.tar.gz` (archivos con fecha de modificación posterior al inicio del completo BASE; los documentos nunca se borran, así que no hace falta registrar bajas). Sin `--tipo` decide `BackupSettings.Decide`. Conserva 14 fechas y el completo de cada diferencial conservado |
| 7 | `restore --backup FECHA --yes` | Respaldo de seguridad (sin borrar por antiguo el elegido); en una transacción vacía el esquema `inventario` y carga el respaldo, también si es de una versión anterior; aplica `database.sql` + scripts y restaura documentos (diferencial: su completo y encima lo nuevo; si falta el completo se niega antes de tocar nada). El menú pide escribir `RESTAURAR` |
| 8 | `admin [--admin-emails A,B] [--domains D]` | Sin opciones, muestra `ADMIN_EMAILS` y `ALLOWED_EMAIL_DOMAINS` de `.env.prod`; con ellas los cambia (misma validación que la instalación), y recrea la API. El rol se recalcula en el próximo login de cada persona. No crea usuarios ni contraseñas |
| A · E | (solo menú) | Administración: **A** muestra toda la configuración y claves de `.env.prod`; **E**, sin LoginControl, abre el navegador como administrador local (enlace de un solo uso, 1 minuto; ver auth.spec). La primera vez se crea su contraseña (PBKDF2 en `ADMIN_PANEL_HASH`); se pide cuando las tres `LOGINCONTROL_*` están puestas, y entonces el acceso directo queda bloqueado por la API. El candado cubre el menú, no a quien puede leer `.env.prod` |
| V | (solo menú) | Editar `.env.prod` tras el mismo candado que **A**: `LOGINCONTROL_*`, `ADMIN_EMAILS`, `ALLOWED_EMAIL_DOMAINS`, `MAIL_*`, `IA_API_KEY` e `IA_MODEL`. Los cambios se juntan, se validan (LoginControl completo o vacío, acceso, correo) y se aplican una vez con `up -d`; si la API no levanta, ofrece volver a lo anterior. Los secretos no se muestran. No edita `PUBLIC_HOST`, `POSTGRES_*`, `JWT_SECRET` ni `OMNIROUTE_*` (romperían la instalación); los puertos van en **O** |
| C | `cert [status]` · `cert trust` · `cert renew --yes` · `cert help` | `trust` agrega la CA a las autoridades de confianza del usuario en Windows (pide confirmación al sistema; en otros SO muestra las instrucciones) y `instalar.ps1` lo ofrece cuando el host es localhost. `renew` regenera el del servidor con la misma CA; instrucciones para instalar `ca.crt` (Windows, Android, iPhone) o usar uno de sistemas |
| P | `schedule-backup` | Respaldo automático (`tecnm respaldar`) según `.env.prod`: `BACKUP_START` (HH:mm, 02:00), `BACKUP_EVERY_HOURS` (divisor de 24, 24), `BACKUP_TYPE` (`completo`\|`diferencial`, diferencial) y `BACKUP_FULL_DAY` (domingo). Programador de tareas (Windows, `schtasks /XML` con `CalendarTrigger` + `Repetition` si es menos de 24 h: corre también en batería y, si a esa hora el equipo estaba apagado o suspendido, corre al volver; usa la sesión del usuario porque Docker Desktop vive ahí) o crontab (Linux: `M H1,H2,… * * *`, reemplaza la línea anterior). `install` lo programa solo; cambiar las variables desde el editor (V) lo vuelve a programar sin reiniciar contenedores. `status` y el panel avisan si falta o si el último respaldo tiene más de `BACKUP_EVERY_HOURS` + 2 h |
| I | `ai status \| install \| test \| disable` | Asistente IA por OmniRoute (ver abajo) |
| T | `tecsito` | Chat con Tecsito a pantalla completa, con su icono animado (`Tui/TecsitoIcon.cs`, mismos píxeles que `TecsitoIcon.vue`; `TECNM_NO_ANIM=1` lo deja quieto). Solo en una terminal, sin `--json`. Usa `/api/assistant/*` con la sesión de `admin:local` (el acceso de **E**) y la cierra al salir; con LoginControl conectado no abre y manda a las pantallas. No crea tickets ni incidentes: si Tecsito prepara un borrador, avisa dónde registrarlo |
| I → 5 | `ai keys list\|add P\|remove P --code-stdin` | API keys de proveedores (cualquiera que OmniRoute soporte). Sin LoginControl no pide nada; conectado, el menú pide la contraseña de la sección Admin y el comando directo exige un código de un solo uso: un ADMIN que entró por LoginControl lo genera en Perfil → Generar código para la CLI (`POST /api/cli/codes`; 8 caracteres, vigencia de 5 minutos, en `cli_auth_codes` solo se guarda su SHA-256, auditado). La CLI lo canjea con un único `UPDATE … WHERE used_at IS NULL AND expires_at > now() … RETURNING` que exige un usuario activo con rol ADMIN; rechazo genérico si falla (el menú da 3 intentos). Por stdin: el código y, en `add`, la key. OmniRoute solo devuelve las keys enmascaradas; `IA_API_KEY` es la única que se puede mostrar (opción 4 del submenú). Tab muestra/oculta lo que se escribe |
| O | `ports \| ports set --web N --api N [--db N\|off] --yes` | Puertos de pantallas (`WEB_PORT`, 6010), proxy de la API (`API_PORT`, 6011) y base de datos (`DB_PORT`, vacío = sin publicar; con valor se suma `docker-compose.dbport.yml`, solo 127.0.0.1). Valida rango 1024-65535, que sean distintos, que no sea 20128 y que estén libres; reconstruye web (la SPA lleva el puerto de la API al compilar) y recrea api y db |
| ? | `help` | Lista todos los comandos (en el menú, la tecla `?`) |
| S | `sandbox seed [--count N]` · `sandbox data` · `sandbox clear --yes` | `seed` muestra el avance por tabla (`[3/11] Programas +100,000`) y al final, como `data`, el total y los de prueba por tabla. Genera (100,000 por omisión, máx. 1,000,000) o borra activos falsos `SBX-######` con nota `sandbox` en la BD de DESARROLLO (`tecnm_inventario_db`, nunca producción), con `generate_series` dentro de Postgres: sin librerías. Tipos, estados, fabricantes, modelos y ubicaciones salen al azar de los existentes. Repetir no duplica; el borrado no toca los activos reales y falla si algún `SBX-` ya tiene historial |
| S | `sandbox urls` | Cómo entrar al sandbox: con el simulador de LoginControl de la API (`Auth:LoginControl:DevStub`, solo Development) imprime `…/api/modules/dev-launch?email=admin@test.local` (ADMIN) y `…?email=usuario@test.local` (USUARIO_GENERAL). Sin cuentas ni contraseñas. Si `database/.env` trae `SANDBOX_LOGINCONTROL_BASE_URL`, `_MODULE_ID` y `_API_KEY` se usa ese LoginControl de pruebas en lugar del simulador |
| S | `sandbox` | La primera vez lo prepara todo: crea `database/.env` con secretos aleatorios, levanta la BD de desarrollo, aplica `database.sql`, los scripts del README y los de ejemplo (`seed-locations-demo`, `seed-assistant-demo`) y configura el simulador de LoginControl (ModuleId y ApiKey aleatorios en `database/.env`, `admin@test.local` como ADMIN); la API recibe `ConnectionStrings__DefaultConnection`, `Jwt__*` y `Auth__*` por variables de entorno. Cada paso se salta si ya está hecho. En el equipo de desarrollo: BD de `database/docker-compose.yml`, `dotnet run` (5112) y vite (5173); Enter los detiene (sin terminal: Ctrl+C) |

Alias de antes: `respaldar`, `estado`, `iniciar`, `detener`, `reiniciar`, `actualizar`, `restaurar`, `ayuda`,
`ia instalar|estado|probar|desactivar`. La tarea programada sigue llamando `tecnm respaldar`.

Instalación: `database/instalar.ps1` (Windows) y `database/instalar.sh` (Linux) compilan el CLI en
`mcr.microsoft.com/dotnet/sdk:10.0` sobre una copia (los `obj/` del contenedor no tocan los del repo; en Linux con el
usuario actual), un solo archivo `win-x64` / `linux-x64` / `linux-arm64` en `backend/tools/TecnmCli/dist`, y lo
registran: Windows en el PATH del usuario + `TECNM_ROOT`; Linux con un lanzador en `/usr/local/bin` (o
`~/.local/bin`) que fija `TECNM_ROOT`. El CLI también encuentra la raíz subiendo desde su carpeta.

Se niega a operar si `.env.prod` falta o tiene secretos débiles (contraseña < 24, JWT < 64).
La CA no publica lista de revocación (igual que mkcert): los navegadores la aceptan; `curl` en
Windows necesita `--ssl-no-revoke`. `ca.key` no sale del servidor.

Verificado (local, 2026-11-09, con el flujo anterior de administrador por contraseña): instalación desde volúmenes vacíos, HTTPS
validando solo contra `ca.crt`, respaldo → cambio → restauración (vuelve al estado del respaldo),
cancelación sin `RESTAURAR`, actualización sobre BD existente, regenerar certificado (CA intacta),
sandbox arranca y cierra sus
procesos, binario linux-x64 compilado en el contenedor del SDK.

## Asistente IA (OmniRoute)

Sin modelo local (decisión 2026-11-29, `odd/tasks/ia-omniroute.md`): la API habla OpenAI estándar con
[OmniRoute](https://github.com/cheaper-inference/OmniRoute) 3.8.54 (MIT; imagen `diegosouzapw/omniroute` fijada por
digest, el repositorio se transfirió de `diegosouzapw`), que reparte entre proveedores externos y cambia de uno a otro
si falla. Lee texto e imágenes (oficios escaneados). Es opcional: perfil `ia`, encendido con `COMPOSE_PROFILES=ia`.

- Servicio `omniroute`: redes `back` (la API le habla en `http://omniroute:20128`) y `egress`, su única salida a internet
  (`back` es interna). Panel y API publicados solo en `127.0.0.1:20128` del servidor: se entra con túnel SSH
  (`ssh -L 20128:127.0.0.1:20128 <usuario>@<servidor>`). `mem_limit: 1g` (en uso ~400-550 MiB), `no-new-privileges`.
- Claves de los proveedores, combos y la clave de la API viven en el volumen `omniroute` (cifradas con
  `OMNIROUTE_API_KEY_SECRET`); `.env.prod` guarda `OMNIROUTE_PASSWORD`, `OMNIROUTE_JWT_SECRET`,
  `OMNIROUTE_API_KEY_SECRET`, `IA_API_KEY` e `IA_MODEL` (combo, `tecnm-asistente` por omisión).
- `tecnm ai install`: genera los tres secretos si faltan (nunca cambia uno existente), enciende `omniroute`, entra al
  panel, crea el combo `tecnm-asistente` (priority: Nemotron 3.5 Super-VL → Gemini 3.1 Flash-Lite → Nemotron 3.5
  Lightning) si no existe y la clave `tecnm-api` con `cacheDefaultMode: bypass` (sin caché de respuestas), la guarda
  como `IA_API_KEY`, conecta NVIDIA y Gemini con sus API keys y recrea `api`; con al menos un proveedor hace `ai test`.
  Las API keys de los proveedores salen de `TECNM_NVIDIA_API_KEY` / `TECNM_GEMINI_API_KEY`, si no de `NVIDIA_API_KEY` /
  `GEMINI_API_KEY` en `.env.prod` (no versionado; nunca en el repositorio); si faltan, el menú las pide sin mostrarlas
  (el comando directo no pregunta). Repetir `ai install` conserva combo, proveedores y clave; una `IA_API_KEY` que
  OmniRoute ya no reconoce (volumen nuevo) se reemplaza. Probado en la instalación local (2026-11-30): de cero y repetido.
- `tecnm ai status` (encendido, clave, combo, memoria) · `tecnm ai test` (una pregunta por el combo: qué modelo contestó
  y en cuánto) · `tecnm ai disable` (borra el contenedor y apaga el perfil; el volumen se conserva).
- La API: `Ia:BaseUrl`, `Ia:ApiKey` (Bearer), `Ia:Model`. Salud con `GET v1/models` (cacheada 30 s). Cada petición
  manda `model` y `reasoning_effort: "none"`; `json_schema` lleva `name`. El log registra qué modelo atendió.
- Si OmniRoute o todos los proveedores fallan: el inventario sigue igual; el asistente responde "no disponible" (400)
  y la carga masiva con IA se oculta. Probado apagando el contenedor (2026-11-29).
- Datos: proveedores externos procesan las preguntas y los resultados que la API les manda. Antes de datos
  institucionales reales, revisar la política de privacidad y retención de cada proveedor y dejar en el combo solo los
  aprobados (OmniRoute puede desviar una petición a otro proveedor configurado si el pedido no está disponible).
