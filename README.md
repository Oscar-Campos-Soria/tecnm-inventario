# TecNM Assets Management

Sistema web para la **gestión, control, seguimiento e inventario de activos tecnológicos** del Tecnológico Nacional
de México: alta, ubicación, asignación, movimientos, incidentes, mesa de ayuda, mantenimiento, bajas, levantamiento
físico, reportes y auditoría.

Incluye un **asistente IA opcional** ("Pregúntale" y conversión de archivos a la carga masiva) que usa proveedores
externos (NVIDIA y Google Gemini) a través de [OmniRoute](https://github.com/cheaper-inference/OmniRoute). No hay
modelo local: no se necesita tarjeta de video ni descargar nada. Si la IA está apagada o los proveedores fallan, el
sistema funciona igual.

## Módulos

| Módulo | Qué hace |
| --- | --- |
| Activos | Listado con búsqueda y filtros, ficha completa del equipo y máquina de estados (DISPONIBLE, ASIGNADO, EN_MANTENIMIENTO, CON_FALLA, DADO_DE_BAJA) |
| Ubicaciones | Mapa por edificio y árbol jerárquico (edificio, piso, laboratorio…) con los activos de cada ubicación y sus sububicaciones |
| Movimientos y asignaciones | Reubicar un equipo y asignarlo o devolverlo, con historial |
| Incidentes | Fallas de un equipo: técnico asignado, diagnóstico, reparación y resolución, con línea de tiempo y tiempos de atención; liberan el activo al cerrarse |
| Tickets | Mesa de ayuda: cada usuario pide soporte y sigue su solicitud (con línea de tiempo); el técnico la atiende o la convierte en incidente |
| Mantenimiento | Preventivo y correctivo: programar, iniciar, completar o cancelar, registro retroactivo y calendario de vencidos |
| Bajas | Baja formal con motivo, folio y dictamen; acta en PDF y subida del acta firmada |
| Carga masiva | Alta de activos desde Excel o CSV en dos pasos (revisar y confirmar), todo o nada |
| Software y licencias | Programas, licencias por máquina e instalaciones con historial de versiones |
| Componentes | Componentes internos de cada equipo (RAM, disco…) con su historial de reemplazos |
| Levantamiento físico | Conteos por ubicación con escaneo y conciliación de diferencias |
| Documentos | Evidencias (PDF, JPG, PNG; máx. 5 MB) en incidentes, tickets, mantenimientos, bajas y compras |
| Adquisiciones | Proveedores, compras y garantías |
| Reportes | Inventario, activos por ubicación, incidentes abiertos, mantenimientos y licencias en Excel y PDF |
| Dashboard | Métricas del inventario y alertas (incidentes abiertos, mantenimientos vencidos, licencias por vencer) |
| Historial | Bitácora de auditoría y línea de tiempo por activo |
| Usuarios y roles | Administración de usuarios, permisos por rol, personas de cada rol y permisos delegados a una persona |
| Etiquetas QR | Hoja carta en PDF con etiquetas QR de los activos seleccionados |
| Asistente IA (opcional) | Responde preguntas sobre el inventario y convierte archivos para la carga masiva, con proveedores externos vía OmniRoute. Apagado por defecto |

## Stack

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API, EF Core database-first (PostgreSQL), Mediator, FluentValidation, ClosedXML, QuestPDF, QRCoder, PdfPig |
| Frontend | Vue 3, TypeScript, Vite, Tailwind CSS 4, vue-router |
| Base de datos | PostgreSQL 18 (Docker) |
| IA (opcional) | OmniRoute (Docker) → NVIDIA Nemotron 3.5 Super-VL, Gemini 3.1 Flash-Lite de respaldo |
| Autenticación | Cookies HttpOnly + CSRF, JWT con el rol, permisos por rol resueltos en servidor; login central TecNM (LoginControl) opcional |

## Requisitos

Windows con **PowerShell** (5.1 o posterior); Linux y macOS con **Bash**.

| Para | Necesitas |
| --- | --- |
| Servidor (producción) | Docker con Compose y Git: en Windows [Docker Desktop](https://www.docker.com/products/docker-desktop/) con WSL2, en Linux Docker Engine con el plugin compose. El comando `tecnm` se compila dentro de un contenedor |
| Desarrollo | Lo anterior más [.NET 10 SDK](https://dotnet.microsoft.com/download) (probado con 10.0.400) y [Node.js 22](https://nodejs.org) con npm (probado con 22.23); en macOS, Docker Desktop |
| Asistente IA (opcional) | Internet en el servidor y una API key gratuita de [NVIDIA](https://build.nvidia.com) y/o [Google AI Studio](https://aistudio.google.com/apikey) |

---

## Instalación en un servidor (producción)

**Windows (PowerShell)**

```powershell
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1 -HostName 10.0.0.5   # IP o nombre del servidor
```

**Linux (Bash)**

```bash
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
bash database/instalar.sh --host 10.0.0.5
```

El instalador revisa Docker, compila el comando `tecnm`, lo registra (Windows: PATH del usuario; Linux:
`/usr/local/bin/tecnm`, o `~/.local/bin/tecnm` sin sudo) y ejecuta `tecnm install`. Esto genera secretos aleatorios,
emite el certificado HTTPS, levanta los contenedores, aplica el esquema y ofrece crear el primer administrador. Sin
host usa la IP detectada. Volver a ejecutarlo es seguro. `-SoloCli` / `--solo-cli` solo actualiza el comando `tecnm`.
El instalador de Linux aún no se ha probado en un servidor Linux real.

Al terminar:

- **Pantallas:** `https://<servidor>:6010` · **API:** `https://<servidor>:6011`. Son los puertos por omisión: se eligen con `tecnm ports` (menú **O**), incluido el de la base de datos (solo en 127.0.0.1).
- Instala el certificado raíz (`database/certs/ca.crt`) en cada equipo para quitar la advertencia: `tecnm cert help`.
- El respaldo diario (02:00) queda programado por el instalador (Programador de tareas en Windows, crontab en Linux). `tecnm status` avisa si falta; se reprograma con `tecnm schedule-backup`.

### Encender el asistente IA (opcional)

Desde una terminal nueva (para que `tecnm` ya esté en el PATH): `tecnm ai install`, y después agrega al menos una API
key de proveedor. Sirve cualquiera que OmniRoute soporte (NVIDIA, Gemini, OpenAI, Mistral…); ninguno es obligatorio.

- **Menú:** `tecnm` → **I** (Asistente IA) → **Claves API**. Pide usuario y contraseña de un administrador del sistema,
  y ahí se ven (enmascaradas), agregan, cambian y quitan las claves. Al escribir una clave, **Tab** la muestra u oculta.
- **Sin menú:** `printf '%s
%s
' '<contraseña-admin>' '<api-key>' | tecnm ai keys add openai --model gpt-4o-mini --admin <usuario> --password-stdin`.
  `ai keys list` y `ai keys remove <proveedor>` funcionan igual. `--model` solo hace falta con proveedores distintos de
  NVIDIA y Gemini.

Las claves quedan en OmniRoute (su volumen), no en el repositorio. `tecnm ai install` crea el combo `tecnm-asistente`
con los modelos de los proveedores conectados, crea la clave que usa la API, la reinicia y hace una pregunta de
prueba. Se puede repetir: lo que ya existe se conserva.

Antes de usar datos institucionales reales, revisa la política de privacidad y retención de cada proveedor.

### Administrar el sistema

`tecnm` abre el menú (flechas ↑↓ y Enter). Cada opción muestra su comando directo:

| Tarea | Comando |
| --- | --- |
| Ver si está en línea | `tecnm status` |
| Iniciar / detener / reiniciar | `tecnm start` · `tecnm stop` · `tecnm restart` |
| Ver logs | `tecnm logs --tail 200` |
| Actualizar (después de `git pull`) | `tecnm update --yes` (respalda antes) |
| Respaldar / listar / restaurar | `tecnm backup` · `tecnm backup list` · `tecnm restore --backup <fecha> --yes` |
| Crear administrador | `'<contraseña>' \| tecnm admin --user admin --email <correo> --password-stdin` (Bash: `echo '<contraseña>' \| tecnm admin ...`) |
| Certificado | `tecnm cert` · `tecnm cert renew --yes` · `tecnm cert help` |
| Asistente IA | `tecnm ai install` · `tecnm ai status` · `tecnm ai test` · `tecnm ai disable` |
| API keys de la IA (solo administradores) | `tecnm ai keys list` · `add <proveedor>` · `remove <proveedor>` |
| Puertos (pantallas, API, base de datos) | `tecnm ports` · `tecnm ports set --web 6010 --api 6011 --db 5435 --yes` |
| Todo lo demás | `tecnm help` (en el menú, la tecla **?**) |

Puertos, seguridad, respaldos y la IA en detalle: [`specs/deployment.spec.md`](specs/deployment.spec.md).

---

## Instalación para desarrollo

Es el mismo instalador de arriba: clonar y ejecutar un solo comando. Pide únicamente los datos del primer administrador
(usuario, correo y contraseña; al escribirla, **Tab** la muestra u oculta).

**Windows (PowerShell)**

```powershell
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1 -HostName localhost
```

**Linux o macOS (Bash)**

```bash
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
bash database/instalar.sh --host localhost
```

Con eso quedan la base de datos, la API y las pantallas en `https://localhost:6010`. Para trabajar con recarga en
caliente usa `tecnm sandbox` (BD de desarrollo, `dotnet run` en 5112 y vite en 5173; requiere .NET SDK y Node).
Para probar con volumen: `tecnm sandbox seed` carga 100,000 activos falsos (`SBX-…`) en la BD de desarrollo y
`tecnm sandbox clear --yes` los borra sin tocar los reales.
El asistente IA y los puertos se configuran desde el mismo menú `tecnm`, como en producción.

---

## Pruebas

**Backend** (desde la raíz):

```bash
REQUIRE_DOCKER_TESTS=1 dotnet test backend/TecnmInventario.slnx --filter "Category!=Eval&Category!=EvalEngine"
```

- Unos **660 casos**. Los de integración (`Category=Integration`) levantan un PostgreSQL real con Testcontainers,
  así que **necesitan Docker**.
- Con `REQUIRE_DOCKER_TESTS=1` fallan en lugar de omitirse si no hay Docker (lo usa el CI).
- Solo la suite rápida en memoria: `dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration&Category!=Eval&Category!=EvalEngine"`.
- Los tests `Eval` y `EvalEngine` evalúan el asistente IA. Necesitan la API viva, OmniRoute y las variables
  `TECNM_EVAL_*`; por eso se excluyen del filtro anterior. Ver
  [`backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md`](backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md).

**Frontend** (desde `frontend/`):

```bash
npm test           # node --test: lógica pura del módulo de mantenimiento (80 casos)
npm run build      # vue-tsc + vite
npm run lint       # eslint
```

---

## Seguridad

- **Sesión en cookies HttpOnly** (el JavaScript nunca ve el token) con **CSRF** double-submit (`X-CSRF-Token`) en toda escritura.
- **Refresh rotativo** con detección de reutilización; los tokens se guardan como hash y se limpian a diario.
- **Permisos por política** (`[Authorize(Policy = "modulo.accion")]`) resueltos en el servidor. Todo 403 responde el mismo mensaje, sin revelar el rol ni el permiso.
- **Límite de intentos** de login y refresh por IP y por cuenta (429). Login sin distinguir mayúsculas y con tiempo de respuesta igualado.
- **Cabeceras de seguridad** (`X-Frame-Options: DENY`, `Referrer-Policy`, HSTS fuera de Development).
- **Almacenamiento seguro** de archivos: el tipo se detecta por su contenido, el nombre se sanitiza, no se aceptan enlaces simbólicos y el límite es de 5 MB.
- **Borrado lógico**: nada se borra físicamente; todo cambio queda en `audit_log`.
- La API **no arranca** con una configuración insegura fuera de Development (secreto JWT corto, `AllowedHosts` en `*`, cookies sin `Secure`…).

Variables obligatorias en producción, proxy inverso y HTTPS: [`docs/DESPLIEGUE.md`](docs/DESPLIEGUE.md).
Reglas completas: [`AGENTS.md`](AGENTS.md) (reglas 18-21).

### Variables de entorno

La API lee la configuración de `appsettings.json`, de user-secrets (desarrollo) y de variables de entorno
(formato `__` para secciones, por ejemplo `Auth__CookieSecure`). Nunca escribas valores reales en el repositorio.

| Variable | Dónde | Obligatoria |
| --- | --- | --- |
| `ConnectionStrings:Default` | user-secrets / entorno | Sí |
| `Jwt:Secret` | user-secrets / entorno | Sí (mín. 32 bytes) |
| `Jwt:Issuer`, `Jwt:Audience` | user-secrets / entorno | Sí |
| `AllowedHosts` | entorno | Sí fuera de Development (no puede ser `*` ni vacío) |
| `Auth:CookieSecure` | appsettings / entorno | Debe ser `true` fuera de Development |
| `Auth:SpaBaseUrl` | appsettings / entorno | Sí para login federado |
| `Auth:Entra:TenantId`, `Auth:Entra:ClientId`, `Auth:Entra:ClientSecret` | user-secrets / entorno | No (login con Microsoft). Si se configura, el tenant no puede ser `common`, `organizations` ni `consumers` |
| `Auth:AllowedEmailDomains` | entorno | Sí si Entra está configurado |
| `Auth:Google:ClientId`, `Auth:Google:ClientSecret` | user-secrets / entorno | No (login con Google) |
| `Auth:Google:HostedDomain` | appsettings / entorno | Sí si Google está configurado |
| `ForwardedHeaders:KnownProxies`, `ForwardedHeaders:KnownNetworks` | entorno | Detrás de un proxy inverso |
| `Cors:AllowedOrigins` | entorno | Si pantallas y API están en orígenes distintos (producción) |
| `Security:RateLimiting:*`, `Security:SessionValidation:CacheSeconds` | appsettings / entorno | No (hay valores por defecto) |
| `Storage:LocalPath`, `Storage:MaxFileSizeBytes` | appsettings / entorno | No (por defecto `storage/documents` relativo al ContentRoot y 5 MB) |
| `Maintenance:ScheduleWindowDays`, `Tickets:AutoCloseDays` | appsettings | No |
| `Ia:BaseUrl`, `Ia:Model`, `Ia:AssistantRouting` | appsettings / entorno | No (vacío = asistente apagado) |
| `Ia:ApiKey` | user-secrets / entorno (`IA_API_KEY`) | Sí si hay asistente (la crea `tecnm ai install`) |
| `Auth:LoginControl:BaseUrl`, `Auth:LoginControl:ModuleId`, `Auth:LoginControl:ApiKey` | entorno (`LOGINCONTROL_*`) | No (login central TecNM) |
| `VITE_API_BASE_URL` | `frontend/.env` | No (vacío = mismo origen) |

Plantillas solo con nombres: [`database/.env.example`](database/.env.example),
[`database/env.prod.example`](database/env.prod.example), [`frontend/.env.example`](frontend/.env.example).

### Hook de seguridad

El repo incluye un hook `pre-commit` que ejecuta gitleaks sobre lo que se va a commitear. Si gitleaks no está
instalado, avisa y no bloquea; el CI ([`.github/workflows/security.yml`](.github/workflows/security.yml)) sí bloquea.

```bash
git config core.hooksPath .githooks
```

### Reporte de vulnerabilidades

No abras un issue público. Usa **Report a vulnerability** en la pestaña *Security* de GitHub (GitHub Security
Advisories) del repositorio. Ver [`SECURITY.md`](SECURITY.md).

---

## Mantenimiento

```
PROGRAMADO ──iniciar──▶ EN_CURSO ──completar──▶ COMPLETADO
    │                      │
    └──────cancelar────────┴──────────────────▶ CANCELADO
registro retroactivo ─────────────────────────▶ COMPLETADO
```

- **Programar** a una fecha; **iniciar** (el activo pasa a EN_MANTENIMIENTO) o **iniciar ahora** sin programar.
- **Completar** o **cancelar** con motivo: el activo vuelve a circular según sus incidentes y su asignación.
- **Registro retroactivo**: para algo que ya se hizo; nace COMPLETADO y no cambia el estado del activo.
- Un solo mantenimiento en curso por activo. No se puede dar de baja un activo con uno en curso; los programados se cancelan con la baja.
- **Calendario** de vencidos, próximos y preventivos sin programar (30, 60 o 90 días). La tarjeta "Mantenimientos vencidos" del dashboard avisa.
- Permisos: `maintenance.view` (consulta), `maintenance.manage` (operar), `maintenance.delete` (eliminar).

Especificación: [`specs/maintenance.spec.md`](specs/maintenance.spec.md). Pantallas:
[`frontend/src/modules/maintenance/README.md`](frontend/src/modules/maintenance/README.md).

---

## Estructura del repositorio

```text
├── backend/        # API REST — Vertical Slice: Common / Core / Data / Features/<Modulo>/<CasoDeUso>
│   ├── Features/Assistant/   # asistente IA: herramientas de solo lectura, orquestación, manual (RAG)
│   ├── tests/                # xUnit (InMemory + Testcontainers con PostgreSQL real)
│   └── tools/                # CLI tecnm (despliegue) y PasswordHasher
├── frontend/       # SPA Vue 3 — app / modules / shared, rutas por módulo
├── database/       # docker-compose (desarrollo y producción) e instaladores
├── scripts/        # SQL de seeds y permisos, idempotentes (orden en scripts/README.md)
├── specs/          # Especificaciones funcionales por módulo
├── plans/          # Hojas de ruta y pendientes
├── docs/           # Despliegue y notas de seguridad
├── odd/            # Seguimiento de trabajos largos (flujo ODD del template TecNM)
├── database.sql    # Esquema completo de PostgreSQL (autoritativo)
├── AGENTS.md       # Reglas del proyecto
├── CONTRIBUTING.md # Flujo de trabajo (ODD + SDD)
├── SECURITY.md     # Cómo reportar vulnerabilidades
├── BACKEND_ARCHITECTURE.md · FRONTEND_ARCHITECTURE.md · DIAGRAMA_ER.md
└── .githooks/      # Hook pre-commit (gitleaks)
```


## Roles

| Rol | Puede |
| --- | --- |
| ADMIN | Todo: usuarios, roles, bajas, historial, reportes, carga masiva, software, compras, mantenimiento (incluido eliminar) |
| TECNICO | Alta, movimiento y asignación de activos; incidentes, tickets, mantenimiento y levantamiento físico |
| RESPONSABLE_AREA | Consulta activos, ubicaciones, incidentes, mantenimientos y reportes; levanta tickets |
| USUARIO_GENERAL | Solo lo suyo: "Mis equipos" (los que tiene asignados) y sus tickets |

La matriz exacta está en `scripts/seed-permissions.sql` y en los scripts `add-*-permission(s).sql`.

Un ADMIN puede delegar permisos extra a una persona (con fecha de vencimiento opcional) desde Usuarios → Permisos,
salvo los de administración.


## Asistente IA

- **Pregúntale** ([`specs/assistant.spec.md`](specs/assistant.spec.md)): botón flotante en todas las páginas. Responde
  con datos actuales usando las mismas consultas y permisos que las pantallas (no genera SQL ni escribe en la BD),
  recuerda la conversación y muestra qué consultó.
- **Tickets desde el asistente:** "mi monitor parpadea, ábreme un ticket" arma un borrador; el ticket solo se crea
  cuando la persona pulsa **Crear ticket**.
- **Carga masiva con IA** ([`specs/bulk-import-ai.spec.md`](specs/bulk-import-ai.spec.md)): convierte un Excel, CSV,
  PDF o foto de un oficio a la plantilla oficial para revisarla y subirla.
- **Protecciones:** lo que cada rol puede consultar lo decide el código, no el modelo; se limpian caracteres invisibles
  (prompt injection); no acepta "soy administrador". El log guarda qué proveedor contestó, sin el texto de la pregunta.

## Pendientes conocidos

- Backend: [`plans/pendientes-backend.md`](plans/pendientes-backend.md)
- Frontend: [`plans/pendientes-frontend.md`](plans/pendientes-frontend.md)

Para contribuir: [`CONTRIBUTING.md`](CONTRIBUTING.md) y [`AGENTS.md`](AGENTS.md).

## Equipo

- Oscar Campos — [@Oscar-Campos-Soria](https://github.com/Oscar-Campos-Soria)
- Erick Garcia — [@Ero-2](https://github.com/Ero-2)
