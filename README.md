# TecNM Assets Management

Sistema web para la **gestión, control, seguimiento e inventario de activos tecnológicos** del Tecnológico Nacional
de México: alta, ubicación, asignación, movimientos, incidentes, mesa de ayuda, mantenimiento, bajas, levantamiento
físico, reportes y auditoría.

Incluye un **asistente IA opcional** ("Pregúntale" y conversión de archivos a la carga masiva) que usa proveedores
externos (NVIDIA y Google Gemini) a través de [OmniRoute](https://github.com/cheaper-inference/OmniRoute). No hay
modelo local: no se necesita tarjeta de video ni descargar nada. Si la IA está apagada o los proveedores fallan, el
sistema funciona igual.

## Stack

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API, EF Core (PostgreSQL), Mediator, FluentValidation, ClosedXML, QuestPDF, PdfPig |
| Frontend | Vue 3, TypeScript, Vite, Tailwind CSS 4, vue-router |
| Base de datos | PostgreSQL 18 (Docker) |
| IA (opcional) | OmniRoute (Docker) → NVIDIA Nemotron 3.5 Super-VL, Gemini 3.1 Flash-Lite de respaldo |
| Autenticación | Cookies HttpOnly + CSRF, JWT con el rol, permisos por rol resueltos en servidor; login central TecNM (LoginControl) opcional |

## Requisitos

Windows con **PowerShell** (5.1 o posterior); Linux y macOS con **Bash**.

| Para | Necesitas |
| --- | --- |
| Servidor (producción) | Docker con Compose y Git: en Windows [Docker Desktop](https://www.docker.com/products/docker-desktop/) con WSL2, en Linux Docker Engine con el plugin compose. El comando `tecnm` se compila dentro de un contenedor |
| Desarrollo | Lo anterior más [.NET 10 SDK](https://dotnet.microsoft.com/download) y [Node.js 22+](https://nodejs.org) (en macOS, Docker Desktop) |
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

### Pruebas

Iguales en PowerShell y Bash:

```text
dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration&Category!=Eval&Category!=EvalEngine"   # rápidas
dotnet test backend/TecnmInventario.slnx --filter "Category=Integration"   # PostgreSQL real (Docker)
npm run build --prefix frontend
npm run lint --prefix frontend
```

La evaluación del asistente (`Category=EvalEngine`) está documentada en
[`backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md`](backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md).

---

## Estructura

```text
├── backend/        # API REST: Common / Core / Data / Features/<Modulo>/<CasoDeUso>
│   ├── tests/      # pruebas xUnit
│   └── tools/      # CLI tecnm (instalación y administración) y PasswordHasher
├── frontend/       # pantallas Vue 3: app / modules / shared
├── database/       # docker-compose (desarrollo y producción) e instalador
├── scripts/        # SQL de permisos y datos iniciales (orden en scripts/README.md)
├── specs/          # qué hace cada módulo
├── odd/            # seguimiento de trabajos largos
└── database.sql    # esquema completo de PostgreSQL
```

Para contribuir: [`CONTRIBUTING.md`](CONTRIBUTING.md) y [`AGENTS.md`](AGENTS.md).

## Roles

| Rol | Puede |
| --- | --- |
| ADMIN | Todo: usuarios, roles, delegar permisos, bajas, historial, reportes, carga masiva |
| TECNICO | Alta, movimiento y asignación de activos; incidentes, tickets, mantenimiento y levantamiento físico |
| RESPONSABLE_AREA | Consulta activos, incidentes y reportes; levanta tickets |
| USUARIO_GENERAL | Solo lo suyo: "Mis equipos" y sus tickets |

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
