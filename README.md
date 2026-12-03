<div align="center">

# TecNM Assets Management

**Sabe qué equipos hay, dónde están, quién los tiene y en qué estado, sin hojas de Excel.**

Sistema web para la gestión, control y seguimiento de los activos tecnológicos del
Tecnológico Nacional de México: de la compra a la baja formal, con auditoría de cada cambio.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Vue 3](https://img.shields.io/badge/Vue-3-42b883?logo=vuedotjs&logoColor=white)
![PostgreSQL 18](https://img.shields.io/badge/PostgreSQL-18-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Tailwind 4](https://img.shields.io/badge/Tailwind-4-06B6D4?logo=tailwindcss&logoColor=white)

[Instalar en 5 minutos](#instalación-en-5-minutos) ·
[Qué hace](#qué-hace) ·
[El comando `tecnm`](#el-comando-tecnm) ·
[Seguridad](#seguridad) ·
[Contribuir](#contribuir)

</div>

---

## Instalación en 5 minutos

Necesitas **Docker** (con Compose) y **Git**. Nada más: el comando `tecnm` se compila dentro de un contenedor.

```powershell
# Windows (PowerShell)
git clone https://github.com/Oscar-Campos-Soria/tecnm-inventario tecnm-inventario
cd tecnm-inventario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1 -HostName localhost
```

```bash
# Linux / macOS (Bash)
git clone https://github.com/Oscar-Campos-Soria/tecnm-inventario tecnm-inventario
cd tecnm-inventario
bash database/instalar.sh --host localhost
```

El instalador hace todo y solo te pregunta por el **primer administrador** (usuario, correo y contraseña; con **Tab**
la ves u ocultas mientras la escribes):

1. Revisa Docker y compila el comando `tecnm`.
2. Genera secretos aleatorios y un certificado HTTPS con una CA propia.
3. Levanta la base de datos, la API y las pantallas, y aplica el esquema.
4. **Programa el respaldo diario** de las 02:00.

Al terminar entra a **https://localhost:6010**. *(Este camino es para usar o desplegar el sistema. Si vas a
programar, ve a [Desarrollo](#desarrollo): ahí no necesitas esta instalación.)* En un servidor, cambia `localhost` por su IP o nombre
(`-HostName 10.0.0.5`). Volver a ejecutar el instalador es seguro.

> El instalador de Linux todavía no se ha probado en un servidor Linux real.

---

## Qué hace

| Módulo | Qué resuelve |
| --- | --- |
| **Activos** | Listado con búsqueda y filtros, ficha completa y máquina de estados: `DISPONIBLE`, `ASIGNADO`, `EN_MANTENIMIENTO`, `CON_FALLA`, `DADO_DE_BAJA` |
| **Ubicaciones** | Mapa por edificio y árbol (edificio, piso, laboratorio…) con los activos de cada lugar y sus sububicaciones |
| **Movimientos y asignaciones** | Reubicar un equipo, asignarlo o devolverlo, con historial |
| **Incidentes** | Fallas con técnico, diagnóstico, reparación y línea de tiempo; liberan el activo al cerrarse |
| **Tickets** | Mesa de ayuda: cada usuario pide soporte y sigue su solicitud; el técnico la atiende o la convierte en incidente |
| **Mantenimiento** | Preventivo y correctivo: programar, iniciar, completar o cancelar, registro retroactivo y calendario de vencidos |
| **Bajas** | Baja formal con motivo, folio y dictamen; acta en PDF y subida del acta firmada |
| **Carga masiva** | Altas desde Excel o CSV en dos pasos (revisar y confirmar), todo o nada |
| **Levantamiento físico** | Conteos por ubicación con escaneo y conciliación de diferencias |
| **Software y licencias** | Programas, licencias por máquina e instalaciones con historial de versiones |
| **Componentes** | RAM, disco y demás piezas de cada equipo, con historial de reemplazos |
| **Adquisiciones** | Proveedores, compras y garantías |
| **Documentos** | Evidencias (PDF, JPG, PNG; máx. 5 MB) en incidentes, tickets, mantenimientos, bajas y compras |
| **Etiquetas QR** | Hoja carta en PDF con las etiquetas de los activos seleccionados |
| **Reportes y dashboard** | Inventario, ubicaciones, incidentes, mantenimientos y licencias en Excel y PDF; alertas de vencidos |
| **Historial** | Bitácora de auditoría y línea de tiempo por activo |
| **Usuarios y roles** | Permisos por rol, personas de cada rol y permisos delegados con fecha de vencimiento |
| **Asistente IA** *(opcional)* | "Pregúntale" y conversión de archivos a la carga masiva. Apagado por defecto |

---

## Cómo está armado

```mermaid
flowchart LR
    U([Navegador]) -->|":6010 pantallas"| W
    U -->|":6011 API"| W
    subgraph docker [Docker Compose]
        W["web<br/>nginx + Vue 3<br/><i>los dos únicos puertos</i>"] -->|"proxy interno"| A["api<br/>ASP.NET Core · .NET 10<br/><i>sin puerto publicado</i>"]
        A --> D[("db<br/>PostgreSQL 18<br/><i>sin puerto publicado</i>")]
        A -.->|opcional| O["omniroute<br/>pasarela de IA"]
    end
    O -.->|HTTPS| P(["NVIDIA · Gemini · OpenAI…"])
```

- **Dos puertos, los dos en `web`**: `6010` sirve las pantallas y `6011` es la API (nginx la reenvía por dentro). La API
  y la base de datos **no publican puertos**; viven en redes internas de Docker. Solo si lo pides, la base se publica en
  `127.0.0.1` con `tecnm ports set --db <puerto>`. Los puertos se cambian con `tecnm ports`.
- **Backend** en *vertical slices*: `Features/<Modulo>/<CasoDeUso>` con Command/Query, Validator, Handler y Response
  (Mediator + FluentValidation). Los controllers solo despachan.
- **Base de datos primero**: `database.sql` es el esquema autoritativo y EF Core se genera a partir de él.
- **Una escritura de negocio = una transacción** que incluye su registro en `audit_log`, con concurrencia optimista
  por `Version` (409 en conflicto).

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core, EF Core (database-first), Mediator, FluentValidation, ClosedXML, QuestPDF, QRCoder, PdfPig |
| Frontend | Vue 3 (`<script setup lang="ts">`), TypeScript, Vite, Tailwind CSS 4, vue-router |
| Datos | PostgreSQL 18 en Docker |
| IA *(opcional)* | OmniRoute → proveedores externos. Sin modelo local: no hace falta tarjeta de video |
| Autenticación | Cookies HttpOnly + CSRF, JWT solo con el rol, permisos resueltos en el servidor, login central TecNM (LoginControl) opcional |

---

## El comando `tecnm`

El instalador deja `tecnm` en tu PATH. Abre una terminal nueva y escribe `tecnm` para el **menú**
(flechas ↑↓ y Enter; la tecla **?** lista todos los comandos). Cada opción muestra su comando directo.

El panel del menú y `tecnm status` muestran **dónde corre cada servicio** y marcan `○ apagado` lo que no está
levantado:

```text
● Pantallas            https://localhost:6010
● API                  https://localhost:6011
● Base de datos        red interna de Docker
○ Asistente IA         apagado
○ Sandbox (pantallas)  apagado
```

| Quiero… | Comando |
| --- | --- |
| Ver qué corre y dónde | `tecnm status` |
| Iniciar · detener · reiniciar | `tecnm start` · `tecnm stop` · `tecnm restart` |
| Ver logs | `tecnm logs --tail 200` |
| **Actualizar** después de `git pull` | `tecnm update --yes` (respalda antes) |
| Respaldar · listar · restaurar | `tecnm backup` · `tecnm backup list` · `tecnm restore --backup <fecha> --yes` |
| Elegir los puertos | `tecnm ports` · `tecnm ports set --web 6010 --api 6011 --db 5435 --yes` |
| Crear un administrador | `tecnm admin --user admin --email <correo> --password-stdin` |
| Certificado HTTPS | `tecnm cert` · `tecnm cert trust` · `tecnm cert renew --yes` · `tecnm cert help` |
| Programar el respaldo diario | `tecnm schedule-backup` (el instalador ya lo hace) |
| Asistente IA | `tecnm ai install` · `status` · `test` · `disable` |
| API keys de la IA | `tecnm ai keys list` · `add <proveedor>` · `remove <proveedor>` |
| Desarrollar con recarga en caliente | `tecnm sandbox` |
| Datos de prueba | `tecnm sandbox seed` · `tecnm sandbox clear --yes` · `tecnm sandbox credentials` · `tecnm sandbox admin --user U --email E --password-stdin` |
| Todo lo demás | `tecnm help` |

Todos los comandos aceptan `--json` (un objeto JSON en stdout) y devuelven códigos de salida estables:
`0` bien · `1` falló · `2` uso incorrecto · `3` falta `--yes` · `4` falta un requisito (Docker, instalación).
Detalle de cada comando: [`specs/deployment.spec.md`](specs/deployment.spec.md).

### Respaldos

`tecnm backup` guarda la base de datos (`pg_dump`) y los documentos en `database/backups/`, y conserva los últimos
14. El instalador programa uno diario a las 02:00 (Programador de tareas en Windows, crontab en Linux) y
`tecnm status` avisa si falta. `tecnm restore` saca un respaldo de seguridad antes de reemplazar los datos.
**Copia los respaldos también fuera del servidor.**

### Puertos

Por omisión: pantallas `6010`, API `6011`. Con `tecnm ports` (menú **O**) eliges los tres: pantallas, API y base de
datos. La base solo se publica en `127.0.0.1` y únicamente si le das un puerto. El comando valida el rango
(1024-65535), que no se repitan y que estén libres, y reconstruye las pantallas porque llevan el puerto de la API fijo.

---

## Asistente IA (opcional)

- **Pregúntale**: botón flotante que responde con datos actuales usando las mismas consultas y permisos que las
  pantallas. No genera SQL ni escribe en la base. Un ticket solo se crea cuando la persona pulsa **Crear ticket**.
- **Carga masiva con IA**: convierte un Excel, CSV, PDF o foto de un oficio a la plantilla oficial para revisarla.
- **Protecciones**: lo que cada rol puede consultar lo decide el código, no el modelo; se limpian caracteres
  invisibles (prompt injection) y no acepta "soy administrador".

Si la IA está apagada o los proveedores fallan, el sistema funciona igual.

**Encenderla:**

```bash
tecnm ai install        # enciende OmniRoute y crea el combo de modelos
```

Después agrega **al menos una API key de cualquier proveedor** que OmniRoute soporte (NVIDIA, Gemini, OpenAI,
Mistral…); ninguno es obligatorio:

- **Menú:** `tecnm` → **I** → **Claves API**. Pide usuario y contraseña de un **administrador del sistema** y ahí se
  ven (enmascaradas), agregan, cambian y quitan las claves.
- **Sin menú:**

  ```bash
  printf '%s\n%s\n' '<contraseña-admin>' '<api-key>' \
    | tecnm ai keys add openai --model gpt-4o-mini --admin <usuario> --password-stdin
  ```

  `--model` solo hace falta con proveedores distintos de NVIDIA y Gemini.

Las claves quedan en el volumen de OmniRoute, nunca en el repositorio. OmniRoute solo devuelve las claves
enmascaradas, así que ni siquiera un administrador puede volver a verlas completas.
Antes de usar datos institucionales reales, revisa la política de privacidad y retención de cada proveedor.

---

## Roles

| Rol | Puede |
| --- | --- |
| `ADMIN` | Todo: usuarios, roles, bajas, historial, reportes, carga masiva, software, compras y mantenimiento |
| `TECNICO` | Alta, movimiento y asignación de activos; incidentes, tickets, mantenimiento y levantamiento físico |
| `RESPONSABLE_AREA` | Consulta activos, ubicaciones, incidentes, mantenimientos y reportes; levanta tickets |
| `USUARIO_GENERAL` | Solo lo suyo: "Mis equipos" y sus tickets |

Un ADMIN puede delegar permisos extra a una persona, con fecha de vencimiento opcional, desde Usuarios → Permisos
(salvo los de administración). La matriz exacta está en `scripts/seed-permissions.sql` y en los `add-*-permission(s).sql`.

---

## Desarrollo

Programar y desplegar son **dos caminos distintos**. Para programar no necesitas el instalador completo (ese construye
las imágenes de producción, el certificado HTTPS, los puertos y el respaldo diario): usas el sandbox, que corre la API
y las pantallas directo en tu máquina con recarga en caliente. Docker solo levanta la base de datos.

| | **Programar** (sandbox) | **Desplegar / usar** (producción) |
| --- | --- | --- |
| Para qué | Editar código y ver el cambio al guardar | Que otras personas usen el sistema |
| Qué corre | API (`dotnet`, :5112) y pantallas (Vite, :5173) en tu equipo; solo la BD en Docker | Todo en Docker: web, API y BD |
| Necesitas | Docker, Git, **.NET 10 SDK**, **Node 22** | Docker y Git |
| Se arranca con | `tecnm sandbox` | `instalar.ps1` / `instalar.sh` |
| Datos | De prueba, aparte de los reales | Los reales |

**Primera vez** (clon nuevo, desde la raíz del repo):

```bash
git clone https://github.com/Oscar-Campos-Soria/tecnm-inventario tecnm-inventario
cd tecnm-inventario
dotnet run --project backend/tools/TecnmCli -- sandbox
```

Con el SDK instalado no hace falta compilar el comando `tecnm` en Docker; `dotnet run` lo ejecuta directo. Si prefieres
tenerlo en el PATH: `database/instalar.ps1 -SoloCli` (Windows) o `bash database/instalar.sh --solo-cli`, y desde
entonces basta `tecnm sandbox`.

La **primera vez** el sandbox lo prepara todo solo: crea `database/.env` con contraseñas aleatorias, levanta la BD de
desarrollo (puerto 5433), le aplica el esquema y los scripts, crea **una cuenta de prueba por rol** y le pasa a la API
sus secretos por variables de entorno. No hay user-secrets que configurar. Después abre http://localhost:5173.

Las cuentas (`sbx_admin`, `sbx_tecnico`, `sbx_responsable`, `sbx_usuario`) usan contraseñas aleatorias que **persisten**:
se guardan en `database/sandbox-credenciales.txt` (no se versiona), se muestran cada vez que arranca el sandbox y con
`tecnm sandbox credentials`. Son solo para la BD de desarrollo; producción no crea usuarios con contraseñas conocidas.

```bash
tecnm sandbox            # BD de desarrollo + API :5112 + pantallas :5173 (Enter detiene)
tecnm sandbox seed       # 100,000 activos falsos SBX-###### para probar con volumen
tecnm sandbox clear --yes
```

Los datos de prueba se generan dentro de Postgres, solo en la **base de desarrollo** (nunca en producción), y el
borrado no toca los activos reales. Probado con .NET 10.0.400 y Node 22.23.

**Del cambio a producción:** cuando algo funciona en el sandbox, en el servidor haces `git pull` y
`tecnm update --yes` (respalda, reconstruye las imágenes y reinicia).

<details>
<summary><b>Pruebas</b></summary>

**Backend** (desde la raíz):

```bash
REQUIRE_DOCKER_TESTS=1 dotnet test backend/TecnmInventario.slnx --filter "Category!=Eval&Category!=EvalEngine"
```

- Unos **720 casos** (327 rápidos y 393 de integración). Los de integración levantan un PostgreSQL real con Testcontainers, así que **necesitan Docker**.
- Con `REQUIRE_DOCKER_TESTS=1` fallan en lugar de omitirse si no hay Docker (lo usa el CI).
- Solo la suite rápida en memoria:
  `dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration&Category!=Eval&Category!=EvalEngine"`.
- Los tests `Eval` y `EvalEngine` evalúan el asistente IA y necesitan la API viva, OmniRoute y las variables
  `TECNM_EVAL_*`. Ver [`backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md`](backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md).

**Frontend** (desde `frontend/`):

```bash
npm test           # lógica pura de varios módulos (94 casos)
npm run build      # vue-tsc + vite
npm run lint       # eslint
```

</details>

---

## Seguridad

- **Sesión en cookies HttpOnly** (el JavaScript nunca ve el token) con **CSRF** double-submit en toda escritura.
- **Refresh rotativo** con detección de reutilización; los tokens se guardan como hash.
- **Permisos por política** (`[Authorize(Policy = "modulo.accion")]`) resueltos en el servidor. Todo 403 responde el
  mismo mensaje, sin revelar el rol ni el permiso.
- **Límite de intentos** de login y refresh por IP y por cuenta (429), con tiempo de respuesta igualado.
- **Archivos seguros**: el tipo se detecta por su contenido, el nombre se sanitiza, sin enlaces simbólicos, máx. 5 MB.
- **Nada se borra físicamente** y todo cambio queda en `audit_log`.
- **La API se niega a arrancar** con configuración insegura fuera de Development (secreto JWT corto, `AllowedHosts`
  en `*`, cookies sin `Secure`…).
- **Secretos fuera del repo**: `.env.prod`, certificados y respaldos están ignorados por git, y el CI (gitleaks) bloquea
  lo que se cuele y el hook `pre-commit` lo avisa antes (se activa con `git config core.hooksPath .githooks`).
- **Claves de IA protegidas**: ver o cambiarlas exige ser administrador activo del sistema.

Reportes de vulnerabilidades: **no abras un issue público**; usa *Report a vulnerability* en la pestaña *Security* de
GitHub. Ver [`SECURITY.md`](SECURITY.md). Reglas completas: [`AGENTS.md`](AGENTS.md).

<details>
<summary><b>Variables de entorno de la API</b></summary>

La API lee `appsettings.json`, user-secrets (desarrollo) y variables de entorno (`__` para secciones, por ejemplo
`Auth__CookieSecure`). Nunca escribas valores reales en el repositorio. El CLI y el compose de producción ya las
definen; esta tabla es para quien despliega a mano.

| Variable | Dónde | Obligatoria |
| --- | --- | --- |
| `ConnectionStrings:Default` | user-secrets / entorno | Sí |
| `Jwt:Secret` | user-secrets / entorno | Sí (mín. 32 bytes) |
| `Jwt:Issuer`, `Jwt:Audience` | user-secrets / entorno | Sí |
| `AllowedHosts` | entorno | Sí fuera de Development (no puede ser `*` ni vacío) |
| `Auth:CookieSecure` | appsettings / entorno | Debe ser `true` fuera de Development |
| `Auth:SpaBaseUrl` | appsettings / entorno | Sí para login federado |
| `Auth:Entra:TenantId`, `ClientId`, `ClientSecret` | user-secrets / entorno | No (login con Microsoft). El tenant no puede ser `common`, `organizations` ni `consumers` |
| `Auth:AllowedEmailDomains` | entorno | Sí si Entra está configurado |
| `Auth:Google:ClientId`, `ClientSecret` | user-secrets / entorno | No (login con Google) |
| `Auth:Google:HostedDomain` | appsettings / entorno | Sí si Google está configurado |
| `ForwardedHeaders:KnownProxies`, `KnownNetworks` | entorno | Detrás de un proxy inverso |
| `Cors:AllowedOrigins` | entorno | Si pantallas y API están en orígenes distintos (producción) |
| `Security:RateLimiting:*`, `Security:SessionValidation:CacheSeconds` | appsettings / entorno | No (hay valores por defecto) |
| `Storage:LocalPath`, `Storage:MaxFileSizeBytes` | appsettings / entorno | No (por defecto `storage/documents` y 5 MB) |
| `Maintenance:ScheduleWindowDays`, `Tickets:AutoCloseDays` | appsettings | No |
| `Ia:BaseUrl`, `Ia:Model`, `Ia:AssistantRouting` | appsettings / entorno | No (vacío = asistente apagado) |
| `Ia:ApiKey` | user-secrets / entorno (`IA_API_KEY`) | Sí si hay asistente (la crea `tecnm ai install`) |
| `Auth:LoginControl:BaseUrl`, `ModuleId`, `ApiKey` | entorno (`LOGINCONTROL_*`) | No (login central TecNM) |
| `VITE_API_BASE_URL` | `frontend/.env` | No (vacío = mismo origen) |

Plantillas solo con nombres: [`database/.env.example`](database/.env.example),
[`database/env.prod.example`](database/env.prod.example), [`frontend/.env.example`](frontend/.env.example).
Variables obligatorias, proxy inverso y HTTPS: [`docs/DESPLIEGUE.md`](docs/DESPLIEGUE.md).

</details>

---

## Si algo no funciona

| Síntoma | Qué hacer |
| --- | --- |
| `Docker no responde` (código 4) | Inicia Docker Desktop (con WSL2) o, en Linux, agrega tu usuario al grupo `docker` |
| `tecnm` no se reconoce | Abre una terminal **nueva** (el PATH se actualiza al instalar) o usa `backend\tools\TecnmCli\dist\tecnm.exe` |
| `La ejecución de scripts está deshabilitada` (npm) | Usa `npm.cmd` en lugar de `npm` |
| `El puerto N ya está ocupado` | Elige otro: `tecnm ports set --web … --api … --yes` |
| La API no arranca tras reconstruir | `tecnm logs`. Fuera de Development exige `AllowedHosts`, `Jwt:Secret` largo y `CookieSecure=true`; el compose ya los trae |
| El navegador avisa que el sitio no es seguro (`ERR_CERT_AUTHORITY_INVALID`) | En este equipo: `tecnm cert trust` (el instalador lo ofrece con `localhost`). En otros: instala `database/certs/ca.crt` (`tecnm cert help`) |
| No sé si todo está bien | `tecnm status`: muestra cada servicio, el certificado, el último respaldo y si el diario está programado |

---

## Estructura del repositorio

```text
├── backend/        # API REST: Common / Core / Data / Features/<Modulo>/<CasoDeUso>
│   ├── Features/Assistant/   # asistente IA: herramientas de solo lectura, orquestación, manual (RAG)
│   ├── tests/                # xUnit (en memoria + Testcontainers con PostgreSQL real)
│   └── tools/                # CLI tecnm (despliegue) y PasswordHasher
├── frontend/       # SPA Vue 3: app / modules / shared, rutas por módulo
├── database/       # docker-compose (desarrollo y producción) e instaladores
├── scripts/        # SQL de seeds y permisos, idempotentes (orden en scripts/README.md)
├── specs/          # Especificaciones funcionales por módulo
├── plans/          # Hojas de ruta y pendientes
├── docs/           # Despliegue y notas de seguridad
├── odd/            # Seguimiento de trabajos largos (flujo ODD del template TecNM)
├── database.sql    # Esquema completo de PostgreSQL (autoritativo)
├── AGENTS.md · CONTRIBUTING.md · SECURITY.md
├── BACKEND_ARCHITECTURE.md · FRONTEND_ARCHITECTURE.md · DIAGRAMA_ER.md
└── .githooks/      # Hook pre-commit (gitleaks)
```

<details>
<summary><b>Ciclo de vida de un mantenimiento</b></summary>

```text
PROGRAMADO ──iniciar──▶ EN_CURSO ──completar──▶ COMPLETADO
    │                      │
    └──────cancelar────────┴──────────────────▶ CANCELADO
registro retroactivo ─────────────────────────▶ COMPLETADO
```

- **Programar** a una fecha; **iniciar** (el activo pasa a `EN_MANTENIMIENTO`) o **iniciar ahora** sin programar.
- **Completar** o **cancelar** con motivo: el activo vuelve a circular según sus incidentes y su asignación.
- **Registro retroactivo**: para algo que ya se hizo; nace `COMPLETADO` y no cambia el estado del activo.
- Un solo mantenimiento en curso por activo. No se da de baja un activo con uno en curso; los programados se
  cancelan con la baja.
- **Calendario** de vencidos, próximos y preventivos sin programar (30, 60 o 90 días).
- Permisos: `maintenance.view`, `maintenance.manage`, `maintenance.delete`.

Especificación: [`specs/maintenance.spec.md`](specs/maintenance.spec.md).

</details>

---

## Contribuir

El trabajo sigue el flujo ODD + SDD del [template institucional TecNM](https://github.com/RubenTecNM/TecNM_Project_Template):
primero una especificación en `specs/`, después el código. Antes de proponer un cambio lee
[`CONTRIBUTING.md`](CONTRIBUTING.md) y [`AGENTS.md`](AGENTS.md); este último tiene las reglas obligatorias.

Para activar el hook de seguridad: `git config core.hooksPath .githooks`.

Pendientes conocidos: [backend](plans/pendientes-backend.md) · [frontend](plans/pendientes-frontend.md).

## Equipo

- Oscar Campos: [@Oscar-Campos-Soria](https://github.com/Oscar-Campos-Soria)
- Erick Garcia: [@Ero-2](https://github.com/Ero-2)
