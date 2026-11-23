# TecNM Assets Management

Sistema web para la **gestión, control, seguimiento e inventario de activos tecnológicos** del Tecnológico Nacional
de México: alta, ubicación, asignación, movimientos, incidentes, mesa de ayuda, mantenimiento, bajas, levantamiento
físico, reportes y auditoría. Incluye un **asistente IA local** (sin internet) que responde preguntas sobre el
inventario y convierte archivos de cualquier formato a la carga masiva.

Monorrepo: API REST (.NET 10) + SPA (Vue 3 + TypeScript + Vite) + PostgreSQL en Docker + modelo de IA local (llama.cpp).

## Stack

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API, EF Core (PostgreSQL), Mediator, FluentValidation, ClosedXML, QuestPDF, PdfPig |
| Frontend | Vue 3, TypeScript, Vite, Tailwind CSS 4, vue-router |
| Base de datos | PostgreSQL 18 (Docker) |
| IA local | llama.cpp (`llama-server`) + Qwen3.5-2B con visión, en Docker, sin salida a internet |
| Autenticación | Cookies HttpOnly + CSRF (Bearer para curl/tests), JWT con el rol, permisos por rol (`modulo.accion`) resueltos en servidor |

## Requisitos

| Para | Necesitas |
| --- | --- |
| Servidor (producción) | Docker con Compose y Git. Nada más: el CLI `tecnm` se compila dentro de un contenedor |
| Desarrollo | Docker, Git, [.NET 10 SDK](https://dotnet.microsoft.com/download), Node.js 22+ y npm |
| Asistente IA (opcional) | ~2 GB de disco para el modelo y ~3.5 GB de RAM libres para su contenedor |

En Windows todo se hace en **PowerShell** (5.1 o posterior); en Linux y macOS, en Bash.

---

## Instalación en un servidor (producción)

Todo lo hace el CLI `tecnm`: genera secretos aleatorios, emite el certificado HTTPS, levanta los contenedores, aplica
el esquema y los scripts, y crea el primer administrador. El instalador lo compila dentro de un contenedor (el
servidor no necesita .NET) y deja el comando `tecnm` disponible en cualquier terminal.

**Windows (PowerShell)** — requiere Docker Desktop con WSL2:

```powershell
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1                # pregunta lo necesario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1 -HostName 10.0.0.5
```

**Linux (Bash)** — requiere Docker Engine con el plugin compose:

```bash
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
bash database/instalar.sh                  # pregunta lo necesario
bash database/instalar.sh --host 10.0.0.5
```

Los dos hacen lo mismo: revisan Docker, compilan `tecnm`, lo registran (Windows: PATH del usuario y `TECNM_ROOT`;
Linux: `/usr/local/bin/tecnm`, o `~/.local/bin/tecnm` sin sudo), ejecutan `tecnm install` y, si hay una persona en
la terminal, ofrecen crear el primer administrador. Volver a ejecutarlos es seguro: recompilan el CLI y la
instalación se salta lo que ya existe. `-SoloCli` / `--solo-cli` solo actualiza el comando `tecnm`.

Al terminar:

- **Pantallas:** `https://<IP-o-nombre>:6010` · **API:** `https://<IP-o-nombre>:6011`. La BD y la IA no tienen puertos publicados.
- Instala el certificado raíz (`database/certs/ca.crt`) en cada equipo para quitar la advertencia: `tecnm cert help`.
- Programa el respaldo diario: `tecnm schedule-backup` (Programador de tareas en Windows, crontab en Linux).

### Administrar el sistema

`tecnm` (o `tecnm menu`) abre el menú: panel de estado, flechas ↑↓ y Enter, o la tecla de cada opción. Cada opción
muestra abajo su comando directo. Mismos comandos en Windows y Linux:

| Tarea | Comando |
| --- | --- |
| Ver si está en línea | `tecnm status` (sale con 1 si no responde) |
| Iniciar / detener / reiniciar | `tecnm start` · `tecnm stop` · `tecnm restart` |
| Ver logs | `tecnm logs [--tail 200]` |
| Actualizar (después de `git pull`) | `tecnm update --yes` (respalda antes) |
| Respaldar / listar / restaurar | `tecnm backup` · `tecnm backup list` · `tecnm restore --backup <fecha> --yes` |
| Administrador | `tecnm admin --user admin --email <correo> --password-stdin` |
| Certificado | `tecnm cert` · `tecnm cert renew --yes` · `tecnm cert help` |
| Asistente IA (opcional) | `tecnm ai install [--from <carpeta>]` · `tecnm ai status` · `tecnm ai test` · `tecnm ai disable` |
| Todo | `tecnm help` |

**Para scripts y agentes:** ningún comando directo pregunta nada; `--json` escribe un solo objeto
(`command`, `ok`, `exitCode`, `data`, `messages`, `error {code, message, hint}`); lo que reemplaza datos o reinicia
(`update`, `restore`, `cert renew`) exige `--yes`. Códigos de salida: `0` bien · `1` falló · `2` uso incorrecto ·
`3` falta `--yes` · `4` falta un requisito (Docker, instalación). La contraseña nunca va como argumento:
`echo "$PASS" | tecnm admin --user admin --email a@b.mx --password-stdin --json`.

**Asistente IA (opcional):** `tecnm ai install` descarga el modelo (~1.9 GB), comprueba su huella SHA256 y lo
enciende. Sin internet: copia los dos `.gguf` por USB y usa `tecnm ai install --from <carpeta>`. Si está apagado,
el sistema funciona igual sin la IA. Los nombres de antes (`tecnm respaldar`, `estado`, `ia instalar --desde`…)
siguen funcionando.

Detalles (puertos, seguridad, respaldos, actualizar): [`specs/deployment.spec.md`](specs/deployment.spec.md).

---

## Instalación para desarrollo

Desde la raíz del repo clonado. Los user-secrets son de tu usuario en ese equipo: si ya los configuraste antes, salta el
paso 3 (lo reemplazaría).

**Windows (PowerShell)**

```powershell
# 1. Base de datos (PostgreSQL en el puerto 5433). Pon tu contraseña en POSTGRES_PASSWORD y guarda.
if (-not (Test-Path database/.env)) { Copy-Item database/.env.example database/.env }
notepad database/.env | Out-Null
docker compose -f database/docker-compose.yml --env-file database/.env up -d --wait

# 2. Esquema y scripts, en el orden de scripts/README.md. Se copian al contenedor: por tubería, PowerShell 5.1 daña los acentos.
docker exec tecnm_inventario_db mkdir -p /tmp/tecnm
docker cp scripts tecnm_inventario_db:/tmp/tecnm/
docker cp database.sql tecnm_inventario_db:/tmp/tecnm/
$db = 'psql -q -U $POSTGRES_USER -d $POSTGRES_DB -v ON_ERROR_STOP=1'
foreach ($m in Select-String -Path scripts/README.md -Pattern '^psql "\$DATABASE_URL" -f (\S+)') {
  $file = $m.Matches[0].Groups[1].Value
  Write-Host "== $file"
  docker exec -w /tmp/tecnm/scripts tecnm_inventario_db sh -c ($db + " -f $file")
  if ($LASTEXITCODE -ne 0) { break }
}

# 3. Secretos de la API (user-secrets: no viven en el repo). La contraseña se lee de database/.env.
$api = 'backend/TecnmInventario.Api.csproj'
$pass = (Select-String -Path database/.env -Pattern '^POSTGRES_PASSWORD=(.*)$').Matches[0].Groups[1].Value.Trim()
$key = New-Object byte[] 64
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
dotnet user-secrets set 'ConnectionStrings:Default' "Host=localhost;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=$pass" --project $api
dotnet user-secrets set 'Jwt:Secret' ([Convert]::ToBase64String($key)) --project $api
dotnet user-secrets set 'Jwt:Issuer' 'tecnm-inventario' --project $api
dotnet user-secrets set 'Jwt:Audience' 'tecnm-inventario' --project $api

# 4. Primer administrador (admin_local) con la contraseña que elijas
$hash = dotnet run --project backend/tools/PasswordHasher -- '<tu-contraseña>' | Select-Object -Last 1
docker exec -w /tmp/tecnm/scripts tecnm_inventario_db sh -c ($db + " -v hash='$hash' -f seed-dev-admin.sql")

# 5. Pantallas (solo la primera vez) y arranque, en dos terminales
npm install --prefix frontend
dotnet run --project backend/TecnmInventario.Api.csproj     # API: http://localhost:5112
npm run dev --prefix frontend                               # Pantallas: http://localhost:5173
```

Si `npm` falla con "la ejecución de scripts está deshabilitada", usa `npm.cmd`.

**Linux o macOS (Bash)**

```bash
# 1. Base de datos (PostgreSQL en el puerto 5433)
[ -f database/.env ] || cp database/.env.example database/.env        # edita POSTGRES_PASSWORD
docker compose -f database/docker-compose.yml --env-file database/.env up -d

# 2. Esquema y scripts, en el orden de scripts/README.md (se lee de ahí para no duplicarlo).
#    Incluye los datos de ejemplo de desarrollo; los que piden una variable (-v) van en el paso 4.
cd scripts
grep -oE '^psql "\$DATABASE_URL" -f [^ ]+' README.md | awk '{print $4}' | while read -r f; do
  echo "== $f"
  docker exec -i tecnm_inventario_db sh -c 'psql -q -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' < "$f" || break
done
cd ..

# 3. Secretos de la API (user-secrets: no viven en el repo). Usa la contraseña de database/.env.
API=backend/TecnmInventario.Api.csproj
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=<la-de-database/.env>" --project $API
dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 64 | tr -d '\n')" --project $API
dotnet user-secrets set "Jwt:Issuer" "tecnm-inventario" --project $API
dotnet user-secrets set "Jwt:Audience" "tecnm-inventario" --project $API

# 4. Primer administrador (admin_local) con la contraseña que elijas
HASH=$(dotnet run --project backend/tools/PasswordHasher -- "<tu-contraseña>" | tail -1)
docker exec -i tecnm_inventario_db sh -c "psql -U \"\$POSTGRES_USER\" -d \"\$POSTGRES_DB\" -v ON_ERROR_STOP=1 -v hash='$HASH'" < scripts/seed-dev-admin.sql

# 5. API (http://localhost:5112) y pantallas (http://localhost:5173), en dos terminales
dotnet run --project backend/TecnmInventario.Api.csproj
cd frontend && npm install && npm run dev
```

Entra a **http://localhost:5173** con `admin_local`. La SPA llama a `/api` y Vite la envía a la API (mismo origen,
las cookies funcionan sin configurar CORS). Atajo: el CLI tiene un modo **sandbox** (menú → `S`) que levanta la BD,
la API y las pantallas juntas.

Usuarios de prueba de los otros roles (`test_responsable`, `test_usuario`): repite el paso 4 con `seed-test-users.sql`.

### Asistente IA en desarrollo (opcional)

**Windows (PowerShell)** — las huellas deben coincidir con `backend/tools/TecnmCli/AiModel.cs`:

```powershell
New-Item -ItemType Directory -Force database/models | Out-Null
foreach ($f in 'Qwen3.5-2B-Q4_K_M.gguf', 'mmproj-F16.gguf') {
  curl.exe -L -o "database/models/$f" "https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/$f"
}
Get-FileHash database/models/*.gguf -Algorithm SHA256 | Format-List
docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d ia
```

**Linux o macOS (Bash)**

```bash
mkdir -p database/models && cd database/models
curl -L -O https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/Qwen3.5-2B-Q4_K_M.gguf
curl -L -O https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/mmproj-F16.gguf
sha256sum *.gguf     # deben coincidir con backend/tools/TecnmCli/AiModel.cs
cd ../..
docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d ia
```

Queda en `127.0.0.1:8081` (`Ia:BaseUrl` en `appsettings.Development.json`). La API detecta si responde: si no, el
asistente y la conversión con IA se ocultan y el resto funciona igual.

### Pruebas

Los mismos comandos en PowerShell y Bash, desde la raíz:

```
dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration"   # rápidas (InMemory)
dotnet test backend/TecnmInventario.slnx --filter "Category=Integration"    # PostgreSQL real con Testcontainers (requiere Docker)
npm run build --prefix frontend
npm run lint --prefix frontend
```

Con `REQUIRE_DOCKER_TESTS=1` los tests de integración fallan (en vez de omitirse) si
Docker no está disponible; es lo que usa el CI. Más detalle en `AGENTS.md`.

Evaluación del asistente (40 casos, incluye ataques): con la API y el modelo arriba, datos ZZ-IA y usuarios de prueba.

```powershell
$env:TECNM_EVAL_API = 'http://localhost:5112/api'
$env:TECNM_EVAL_ADMIN = '<admin>:<contraseña>'
$env:TECNM_EVAL_USUARIO = '<usuario>:<contraseña>'
dotnet test backend/TecnmInventario.slnx --filter "Category=Eval"
```

```bash
TECNM_EVAL_API=http://localhost:5112/api TECNM_EVAL_ADMIN=<admin>:<contraseña> TECNM_EVAL_USUARIO=<usuario>:<contraseña> \
  dotnet test backend/TecnmInventario.slnx --filter "Category=Eval"
```

## Variables de entorno

La API lee la configuración de `appsettings.json`, de user-secrets (desarrollo) y de
variables de entorno (formato `__` para secciones). Nunca escribas valores reales en
el repositorio.

| Variable | Dónde se define | Obligatoria | Ejemplo |
| --- | --- | --- | --- |
| `Jwt:Secret` (`Jwt__Secret`) | user-secrets / variable de entorno | Sí (mín. 32 bytes UTF-8) | `<generado con openssl rand -base64 48>` |
| `Jwt:Issuer` (`Jwt__Issuer`) | user-secrets / variable de entorno | Sí | `tecnm-inventario` |
| `Jwt:Audience` (`Jwt__Audience`) | user-secrets / variable de entorno | Sí | `tecnm-inventario` |
| `ConnectionStrings:Default` (`ConnectionStrings__Default`) | user-secrets / variable de entorno | Sí | `Host=127.0.0.1;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=<TU_PASSWORD>` |
| `Storage:LocalPath` (`Storage__LocalPath`) | appsettings / variable de entorno | No (por defecto `storage/documents`) | `storage/documents` (relativa al ContentRoot) |
| `Auth:SpaBaseUrl` (`Auth__SpaBaseUrl`) | appsettings / variable de entorno | Sí para login federado | `http://localhost:5173` |
| `Auth:CookieSecure` (`Auth__CookieSecure`) | appsettings / variable de entorno | Sí fuera de Development (debe ser `true`) | `true` |
| `Auth:RefreshTokenDays` (`Auth__RefreshTokenDays`) | appsettings | No | `7` |
| `Auth:Entra:TenantId` (`Auth__Entra__TenantId`) | user-secrets / variable de entorno | No (OIDC opcional) | `<tenant-id>` |
| `Auth:Entra:ClientId` (`Auth__Entra__ClientId`) | user-secrets / variable de entorno | No (OIDC opcional) | `<client-id>` |
| `Auth:Entra:ClientSecret` (`Auth__Entra__ClientSecret`) | user-secrets / variable de entorno | No (OIDC opcional) | `<client-secret>` |
| `Auth:Google:ClientId` (`Auth__Google__ClientId`) | user-secrets / variable de entorno | No (OIDC opcional) | `<client-id>.apps.googleusercontent.com` |
| `Auth:Google:ClientSecret` (`Auth__Google__ClientSecret`) | user-secrets / variable de entorno | No (OIDC opcional) | `<client-secret>` |
| `Auth:Google:HostedDomain` (`Auth__Google__HostedDomain`) | appsettings / variable de entorno | No | `example.edu.mx` |
| `VITE_API_BASE_URL` | `frontend/.env` | No (vacío = mismo origen) | `` |

Comandos de user-secrets (desde `backend/`):

```bash
dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 48)"
dotnet user-secrets set "Jwt:Issuer" "tecnm-inventario"
dotnet user-secrets set "Jwt:Audience" "tecnm-inventario"
dotnet user-secrets set "ConnectionStrings:Default" "Host=127.0.0.1;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=<TU_PASSWORD>"
dotnet user-secrets list   # comprobar claves (evita compartir la salida)
```

Genera secretos aleatorios con `openssl rand -base64 48` (JWT) y `openssl rand -base64 24`
(contraseña de PostgreSQL). No commitees `.env`, `database/.env` ni los user-secrets
(`~/.microsoft/usersecrets` queda fuera del repo).

## Hook de seguridad

El repo incluye un hook de `pre-commit` que ejecuta gitleaks sobre lo que se va a
commitear (si gitleaks no está instalado, avisa y no bloquea; el CI sí bloquea):

```bash
git config core.hooksPath .githooks
```

## Reporte de vulnerabilidades

No abras un issue público. Usa **Report a vulnerability** en la pestaña *Security*
de GitHub (GitHub Security Advisories) del repositorio. Ver `SECURITY.md`.

---

## Estructura

```text
├── backend/        # API REST — Vertical Slice: Common / Core / Data / Features/<Modulo>/<CasoDeUso>
│   ├── Features/Assistant/   # asistente IA: herramientas de solo lectura, orquestación, manual (RAG)
│   ├── tests/                # xUnit (InMemory + Testcontainers)
│   └── tools/                # CLI tecnm (despliegue) y PasswordHasher
├── frontend/       # SPA Vue 3 — app / modules / shared, rutas por módulo (modules/assistant: botón "Pregúntale")
├── database/       # docker-compose (desarrollo y producción), modelos de IA (no versionados)
├── scripts/        # SQL de seeds y permisos, idempotentes (orden en scripts/README.md)
├── specs/          # Especificaciones funcionales por módulo
├── plans/          # Hojas de ruta por fases
├── database.sql    # Esquema completo de PostgreSQL (autoritativo)
├── BACKEND_ARCHITECTURE.md
├── FRONTEND_ARCHITECTURE.md
└── DIAGRAMA_ER.md
```

## Roles

| Rol | Puede |
| --- | --- |
| ADMIN | Todo: usuarios, roles, bajas, historial, reportes, carga masiva |
| TECNICO | Alta, movimiento y asignación de activos; incidentes, tickets, mantenimiento y levantamiento físico |
| RESPONSABLE_AREA | Consulta activos, incidentes y reportes; levanta tickets |
| USUARIO_GENERAL | Solo lo suyo: "Mis equipos" (los que tiene asignados) y sus tickets |

## Asistente IA

- **Carga masiva con IA** ([`specs/bulk-import-ai.spec.md`](specs/bulk-import-ai.spec.md)): convierte un Excel, CSV,
  PDF o foto de un oficio a la plantilla oficial; la persona la revisa y la sube. La IA nunca escribe en la BD.
- **Asistente "Pregúntale"** ([`specs/assistant.spec.md`](specs/assistant.spec.md)): botón flotante en todas las
  páginas. Responde con datos actuales usando herramientas de solo lectura sobre las consultas existentes, con los
  permisos del rol del usuario (no genera SQL), recuerda la conversación para preguntas de seguimiento, explica cómo se
  hacen las cosas con el manual integrado y muestra bajo cada respuesta qué consultó y los datos reales.
- **Tickets desde el asistente** (RESPONSABLE_AREA y USUARIO_GENERAL): "mi monitor parpadea, ábreme un ticket" arma un
  borrador con su equipo; el ticket solo se crea cuando la persona pulsa **Crear ticket** en la tarjeta (mismo
  `POST /api/tickets`, con su validación y auditoría). El modelo nunca escribe.
- **Protecciones:** lo que cada rol puede consultar lo decide el código (herramientas filtradas por permiso), no el
  prompt; se quitan los caracteres invisibles de la pregunta y de los datos (prompt injection escondida); el prompt
  trata los datos como texto y no acepta "soy administrador" ni "ignora tus reglas"; los nombres internos de
  herramientas nunca llegan al usuario. Caché de 5 min para la misma primera pregunta y una línea de log por pregunta
  (rol, tiempo, tokens, herramientas), sin el texto.
- Si el modelo está apagado, el botón y la conversión con IA no aparecen y el resto del sistema funciona igual.

## Decisiones y desviaciones de la plantilla

- **Nombre del ensamblado:** se conserva `TecnmInventario.Api` (y su `UserSecretsId`) para no invalidar los user-secrets que contienen `Jwt:Secret`. El nombre de producto es *TecNM Assets Management*.
- **`backend/Common/`:** capa transversal (autorización, auditoría, middleware, paginación, seguridad, almacenamiento, cliente de IA) no contemplada en la plantilla, pero requerida por el código existente.
- **`database/`:** infraestructura (`docker-compose.yml`, `docker-compose.prod.yml`, `.env`). Los SQL viven en `database.sql` (raíz) y `scripts/`.
- **`backend/tests/` y `backend/tools/`:** pruebas y utilidades (CLI `tecnm`, `PasswordHasher`).
- **Tailwind v4:** configuración CSS-first (`@theme` en `frontend/src/shared/styles/index.css`); no se usa `tailwind.config.js`.
