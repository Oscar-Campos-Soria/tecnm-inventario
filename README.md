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

- **Pantallas:** `https://<servidor>:6010` · **API:** `https://<servidor>:6011`.
- Instala el certificado raíz (`database/certs/ca.crt`) en cada equipo para quitar la advertencia: `tecnm cert help`.
- Programa el respaldo diario: `tecnm schedule-backup` (Programador de tareas en Windows, crontab en Linux).

### Encender el asistente IA (opcional)

1. Pon tus API keys gratuitas en `database/.env.prod` (ese archivo no se versiona; nunca las pongas en el
   repositorio):

   ```text
   NVIDIA_API_KEY=<tu clave de build.nvidia.com>
   GEMINI_API_KEY=<tu clave de aistudio.google.com/apikey>
   ```

2. Desde una terminal nueva (para que `tecnm` ya esté en el PATH), igual en Windows y Linux: `tecnm ai install`

`tecnm ai install` enciende OmniRoute, crea el combo `tecnm-asistente`, conecta los proveedores con esas claves, crea la
clave que usa la API, reinicia la API y hace una pregunta de prueba. Gemini es opcional (respaldo). Si falta una clave
en `.env.prod`, el menú (`tecnm` → IA) la pide sin mostrarla. Se puede repetir: lo que ya existe se conserva. Al cambiar
una clave de proveedor, cámbiala también en el panel de OmniRoute (`http://127.0.0.1:20128` en el servidor).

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
| Todo lo demás | `tecnm help` |

Puertos, seguridad, respaldos y la IA en detalle: [`specs/deployment.spec.md`](specs/deployment.spec.md).

---

## Instalación para desarrollo

Desde la raíz del repositorio clonado. Los pasos 1 a 4 se hacen una sola vez por equipo.

**Windows (PowerShell)**

```powershell
# 1. Base de datos (PostgreSQL en el puerto 5433). Escribe una contraseña en POSTGRES_PASSWORD y guarda.
if (-not (Test-Path database/.env)) { Copy-Item database/.env.example database/.env }
notepad database/.env | Out-Null
docker compose -f database/docker-compose.yml --env-file database/.env up -d --wait

# 2. Esquema y scripts, en el orden de scripts/README.md.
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

# 3. Secretos de la API (se guardan en tu usuario con user-secrets, no en el repo).
$api = 'backend/TecnmInventario.Api.csproj'
$pass = (Select-String -Path database/.env -Pattern '^POSTGRES_PASSWORD=(.*)$').Matches[0].Groups[1].Value.Trim()
$key = New-Object byte[] 64
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
dotnet user-secrets set 'ConnectionStrings:Default' "Host=localhost;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=$pass" --project $api
dotnet user-secrets set 'Jwt:Secret' ([Convert]::ToBase64String($key)) --project $api
dotnet user-secrets set 'Jwt:Issuer' 'tecnm-inventario' --project $api
dotnet user-secrets set 'Jwt:Audience' 'tecnm-inventario' --project $api
dotnet user-secrets set 'Storage:LocalPath' "$PWD/backend/storage/documents" --project $api

# 4. Primer administrador (usuario admin_local) con la contraseña que elijas.
$hash = dotnet run --project backend/tools/PasswordHasher -- '<tu-contraseña>' | Select-Object -Last 1
docker exec -w /tmp/tecnm/scripts tecnm_inventario_db sh -c ($db + " -v hash='$hash' -f seed-dev-admin.sql")

# 5. Arranque (cada vez), en dos terminales.
npm install --prefix frontend                              # solo la primera vez
dotnet run --project backend/TecnmInventario.Api.csproj    # API: http://localhost:5112
npm run dev --prefix frontend                              # Pantallas: http://localhost:5173
```

Si `npm` dice "la ejecución de scripts está deshabilitada", usa `npm.cmd`.

**Linux o macOS (Bash)**

```bash
# 1. Base de datos (PostgreSQL en el puerto 5433). Escribe una contraseña en POSTGRES_PASSWORD y guarda.
[ -f database/.env ] || cp database/.env.example database/.env
${EDITOR:-nano} database/.env
docker compose -f database/docker-compose.yml --env-file database/.env up -d --wait

# 2. Esquema y scripts, en el orden de scripts/README.md.
cd scripts
grep -oE '^psql "\$DATABASE_URL" -f [^ ]+' README.md | awk '{print $4}' | while read -r f; do
  echo "== $f"
  docker exec -i tecnm_inventario_db sh -c 'psql -q -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' < "$f" || break
done
cd ..

# 3. Secretos de la API (se guardan en tu usuario con user-secrets, no en el repo).
API=backend/TecnmInventario.Api.csproj
PASS=$(grep '^POSTGRES_PASSWORD=' database/.env | cut -d= -f2-)
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=tecnm_inventario;Username=tecnm_dev;Password=$PASS" --project $API
dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 64 | tr -d '\n')" --project $API
dotnet user-secrets set "Jwt:Issuer" "tecnm-inventario" --project $API
dotnet user-secrets set "Jwt:Audience" "tecnm-inventario" --project $API
dotnet user-secrets set "Storage:LocalPath" "$PWD/backend/storage/documents" --project $API

# 4. Primer administrador (usuario admin_local) con la contraseña que elijas.
HASH=$(dotnet run --project backend/tools/PasswordHasher -- '<tu-contraseña>' | tail -1)
docker exec -i tecnm_inventario_db sh -c "psql -U \"\$POSTGRES_USER\" -d \"\$POSTGRES_DB\" -v ON_ERROR_STOP=1 -v hash='$HASH'" < scripts/seed-dev-admin.sql

# 5. Arranque (cada vez), en dos terminales.
npm install --prefix frontend                              # solo la primera vez
dotnet run --project backend/TecnmInventario.Api.csproj    # API: http://localhost:5112
npm run dev --prefix frontend                              # Pantallas: http://localhost:5173
```

Entra a **http://localhost:5173** con `admin_local`. Si ya configuraste los user-secrets antes, salta el paso 3 (los
reemplazaría).

### Asistente IA en desarrollo (opcional)

Pon tus API keys en `database/.env` (`NVIDIA_API_KEY`, `GEMINI_API_KEY`; ese archivo no se versiona). El bloque genera
los secretos de OmniRoute, lo enciende, crea el combo, conecta los proveedores con esas claves y le da la clave a la
API. Se puede repetir: salta lo que ya existe.

**Windows (PowerShell)**

```powershell
$envFile = 'database/.env'
function Get-EnvValue($name) { $m = Select-String $envFile -Pattern "^$name=(.*)$"; if ($m) { $m.Matches[0].Groups[1].Value.Trim() } else { '' } }

# Secretos de OmniRoute (solo los que falten).
$text = Get-Content $envFile -Raw
foreach ($k in 'OMNIROUTE_PASSWORD', 'OMNIROUTE_JWT_SECRET', 'OMNIROUTE_API_KEY_SECRET') {
  if ($text -notmatch "(?m)^$k=\S") {
    $b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    $v = [Convert]::ToBase64String($b).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    if ($text -match "(?m)^$k=") { $text = $text -replace "(?m)^$k=.*$", "$k=$v" } else { $text = $text.TrimEnd() + "`n$k=$v`n" }
  }
}
Set-Content $envFile $text -NoNewline -Encoding ascii
docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d --wait omniroute

# Combo, proveedores y clave de la API.
$or = 'http://localhost:20128'
Invoke-RestMethod "$or/api/auth/login" -Method Post -ContentType 'application/json' -Body (@{ password = (Get-EnvValue 'OMNIROUTE_PASSWORD') } | ConvertTo-Json) -SessionVariable s | Out-Null
if (-not ((Invoke-RestMethod "$or/api/combos" -WebSession $s).combos | Where-Object name -eq 'tecnm-asistente')) {
  $combo = @{ name = 'tecnm-asistente'; strategy = 'priority'; models = @('nvidia/nvidia/nemotron-3.5-super-vl-120b-a12b', 'gemini/gemini-3.1-flash-lite', 'nvidia/nvidia/nemotron-3.5-lightning-30b-a3b') }
  Invoke-RestMethod "$or/api/combos" -Method Post -ContentType 'application/json' -Body ($combo | ConvertTo-Json) -WebSession $s | Out-Null
}
$connected = (Invoke-RestMethod "$or/api/providers" -WebSession $s).connections.provider
foreach ($p in 'nvidia', 'gemini') {
  $key = Get-EnvValue "$($p.ToUpper())_API_KEY"
  if ($key -and $connected -notcontains $p) {
    Invoke-RestMethod "$or/api/providers" -Method Post -ContentType 'application/json' -Body (@{ provider = $p; name = "tecnm-$p"; apiKey = $key } | ConvertTo-Json) -WebSession $s | Out-Null
  }
}
$api = 'backend/TecnmInventario.Api.csproj'
if (-not (dotnet user-secrets list --project $api | Select-String '^Ia:ApiKey')) {
  $apiKey = (Invoke-RestMethod "$or/api/keys" -Method Post -ContentType 'application/json' -Body (@{ name = 'tecnm-api-dev'; cacheDefaultMode = 'bypass' } | ConvertTo-Json) -WebSession $s).key
  dotnet user-secrets set 'Ia:ApiKey' $apiKey --project $api
}
```

**Linux o macOS (Bash)**

```bash
envv() { grep "^$1=" database/.env | cut -d= -f2-; }

# Secretos de OmniRoute (solo los que falten).
for k in OMNIROUTE_PASSWORD OMNIROUTE_JWT_SECRET OMNIROUTE_API_KEY_SECRET; do
  if [ -z "$(envv $k)" ]; then
    grep -v "^$k=" database/.env > database/.env.tmp && mv database/.env.tmp database/.env
    echo "$k=$(openssl rand -base64 48 | tr -d '\n=+/')" >> database/.env
  fi
done
docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d --wait omniroute

# Combo, proveedores y clave de la API.
OR=http://localhost:20128; JAR=$(mktemp)
curl -s -c "$JAR" -H 'Content-Type: application/json' -d "{\"password\":\"$(envv OMNIROUTE_PASSWORD)\"}" $OR/api/auth/login > /dev/null
curl -s -b "$JAR" $OR/api/combos | grep -q '"name":"tecnm-asistente"' || curl -s -b "$JAR" -H 'Content-Type: application/json' $OR/api/combos \
  -d '{"name":"tecnm-asistente","strategy":"priority","models":["nvidia/nvidia/nemotron-3.5-super-vl-120b-a12b","gemini/gemini-3.1-flash-lite","nvidia/nvidia/nemotron-3.5-lightning-30b-a3b"]}' > /dev/null
for p in nvidia gemini; do
  KEY=$(envv "$(echo $p | tr a-z A-Z)_API_KEY")
  if [ -n "$KEY" ] && ! curl -s -b "$JAR" $OR/api/providers | grep -q "\"provider\":\"$p\""; then
    curl -s -b "$JAR" -H 'Content-Type: application/json' $OR/api/providers -d "{\"provider\":\"$p\",\"name\":\"tecnm-$p\",\"apiKey\":\"$KEY\"}" > /dev/null
  fi
done
API=backend/TecnmInventario.Api.csproj
dotnet user-secrets list --project $API | grep -q '^Ia:ApiKey' || dotnet user-secrets set "Ia:ApiKey" \
  "$(curl -s -b "$JAR" -H 'Content-Type: application/json' $OR/api/keys -d '{"name":"tecnm-api-dev","cacheDefaultMode":"bypass"}' | sed -n 's/.*"key":"\([^"]*\)".*/\1/p')" --project $API
rm -f "$JAR"
```

Reinicia la API y aparece el botón **Pregúntale**. Para encender OmniRoute las siguientes veces:
`docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d omniroute`. Su panel queda
en http://localhost:20128 (contraseña `OMNIROUTE_PASSWORD` de `database/.env`). Usa solo datos de prueba.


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
