# TecNM Assets Management

Sistema web para la **gestión, control, seguimiento e inventario de activos tecnológicos** del Tecnológico Nacional
de México. Cubre el ciclo de vida completo de cada equipo: alta, ubicación, asignación, movimientos, incidentes,
mantenimiento, baja formal y auditoría. Incluye un **asistente IA local opcional** (sin internet).

Monorrepo: API REST (.NET 10) + SPA (Vue 3 + TypeScript + Vite) + PostgreSQL en Docker.

## Módulos

| Módulo | Qué hace |
| --- | --- |
| Activos | Listado con búsqueda y filtros, ficha completa del equipo y máquina de estados (DISPONIBLE, ASIGNADO, EN_MANTENIMIENTO, CON_FALLA, DADO_DE_BAJA) |
| Ubicaciones | Árbol jerárquico (edificio, piso, laboratorio…) con los activos de cada ubicación y sus sububicaciones |
| Movimientos y asignaciones | Reubicar un equipo y asignarlo o devolverlo, con historial |
| Incidentes | Fallas de un equipo: técnico asignado, diagnóstico, reparación y resolución; liberan el activo al cerrarse |
| Tickets | Mesa de ayuda: cada usuario pide soporte y sigue su solicitud; el técnico la atiende o la convierte en incidente |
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
| Usuarios y roles | Administración de usuarios y permisos por rol |
| Etiquetas QR | Hoja carta en PDF con etiquetas QR de los activos seleccionados |
| Asistente IA (opcional) | Responde preguntas sobre el inventario y convierte archivos para la carga masiva. Apagado por defecto |

## Stack

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API, EF Core database-first (PostgreSQL), Mediator, FluentValidation, ClosedXML, QuestPDF, QRCoder, PdfPig |
| Frontend | Vue 3, TypeScript, Vite, Tailwind CSS 4, vue-router |
| Base de datos | PostgreSQL 18 en Docker (`postgres:18-alpine`) |
| IA local (opcional) | llama.cpp (`llama-server`) + Qwen3.5-2B con visión, en Docker, sin salida a internet |
| Autenticación | Cookies HttpOnly + CSRF (Bearer para curl/tests), JWT con el rol, permisos por rol (`modulo.accion`) resueltos en servidor |

## Estructura del repositorio

```text
├── backend/        # API REST — Vertical Slice: Common / Core / Data / Features/<Modulo>/<CasoDeUso>
│   ├── Features/Assistant/   # asistente IA: herramientas de solo lectura, orquestación, manual (RAG)
│   ├── tests/                # xUnit (InMemory + Testcontainers con PostgreSQL real)
│   └── tools/                # CLI tecnm (despliegue) y PasswordHasher
├── frontend/       # SPA Vue 3 — app / modules / shared, rutas por módulo
├── database/       # docker-compose (desarrollo y producción), instaladores, modelos de IA (no versionados)
├── scripts/        # SQL de seeds y permisos, idempotentes (orden en scripts/README.md)
├── specs/          # Especificaciones funcionales por módulo
├── plans/          # Hojas de ruta y pendientes
├── docs/           # Despliegue y notas de seguridad
├── database.sql    # Esquema completo de PostgreSQL (autoritativo)
├── AGENTS.md       # Reglas del proyecto
├── SECURITY.md     # Cómo reportar vulnerabilidades
├── BACKEND_ARCHITECTURE.md · FRONTEND_ARCHITECTURE.md · DIAGRAMA_ER.md
└── .githooks/      # Hook pre-commit (gitleaks)
```

## Requisitos

| Para | Necesitas |
| --- | --- |
| Desarrollo | Git, [.NET 10 SDK](https://dotnet.microsoft.com/download) (probado con 10.0.400), Node.js 22 con npm (probado con 22.23), Docker con Compose (probado con Docker 29 y Compose v5) |
| Servidor (producción) | Docker con Compose y Git. Nada más: el CLI `tecnm` se compila dentro de un contenedor |
| Asistente IA (opcional) | ~2 GB de disco para el modelo y ~3.5 GB de RAM libres para su contenedor |

En Windows todo se hace en **PowerShell** (5.1 o posterior); en Linux y macOS, en Bash. Todos los comandos se
ejecutan desde la raíz del repositorio.

---

## Instalación para desarrollo

Puertos: BD en `127.0.0.1:5433`, API en `http://localhost:5112`, pantallas en `http://localhost:5173`.

### 1. Base de datos

Copia la plantilla y define las variables `POSTGRES_USER`, `POSTGRES_DB` y `POSTGRES_PASSWORD`
(`database/.env` no se versiona):

```bash
[ -f database/.env ] || cp database/.env.example database/.env     # edita POSTGRES_PASSWORD
docker compose -f database/docker-compose.yml --env-file database/.env up -d
```

El contenedor se llama `tecnm_inventario_db`.

### 2. Esquema y scripts SQL

El orden autoritativo está en [`scripts/README.md`](scripts/README.md). Todos los scripts son idempotentes:

| # | Script | Nota |
| --- | --- | --- |
| 1 | `database.sql` (raíz) | Esquema completo |
| 2 | `seed-database.sql` | Catálogos |
| 3 | `seed-permissions.sql` | Matriz de permisos |
| 4 | `seed-documents.sql` | Tabla y reglas de documentos |
| 5 | `add-procurement-permission.sql` | |
| 6 | `add-incidents-permissions.sql` | |
| 7 | `seed-users-view-permission.sql` | |
| 8 | `add-auth-sessions.sql` | Sesiones y login federado |
| 9 | `add-tickets.sql` | Mesa de ayuda |
| — | `add-maintenance-fields.sql` | **OBSOLETO: no ejecutar** (lo sustituye `add-maintenance-workflow.sql`) |
| 10 | `add-inventory-counts.sql` | Levantamiento físico |
| 11 | `add-admin-permissions.sql` | |
| 12 | `add-locations-view-permission.sql` | |
| 13 | `add-assistant-permission.sql` | |
| 14 | `add-assistant-ticket-permission.sql` | |
| 15 | `restrict-general-user.sql` | USUARIO_GENERAL solo ve lo suyo |
| 16 | `deactivate-system-account.sql` | |
| 17 | `add-users-manage-permission.sql` | |
| 18 | `add-app-users-lower-indexes.sql` | |
| 19 | `add-maintenance-workflow.sql` | Flujo de mantenimiento |
| 20 | `add-maintenance-permissions.sql` | |
| — | `seed-locations-demo.sql` | OPCIONAL, solo desarrollo: árbol de ejemplo |
| — | `seed-assistant-demo.sql` | OPCIONAL, solo desarrollo: fabricantes y modelos de ejemplo |
| — | `seed-test-users.sql`, `seed-dev-admin.sql` | OPCIONALES, solo desarrollo: usuarios (paso 4) |

**Linux o macOS (Bash).** Aplica los obligatorios en ese orden, leído de `scripts/README.md` para no duplicarlo:

```bash
cd scripts
grep -E '^psql "\$DATABASE_URL" -f ' README.md | grep -v OPCIONAL | awk '{print $4}' | while read -r f; do
  echo "== $f"
  docker exec -i tecnm_inventario_db sh -c 'psql -q -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' < "$f" || break
done
cd ..
```

Datos de ejemplo (opcional):

```bash
for f in seed-locations-demo.sql seed-assistant-demo.sql; do
  docker exec -i tecnm_inventario_db sh -c 'psql -q -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' < "scripts/$f"
done
```

**Windows (PowerShell).** Los scripts se copian al contenedor, porque por tubería PowerShell 5.1 daña los acentos.
Este bucle aplica también los dos opcionales de demo:

```powershell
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
```

### 3. Secretos de la API (user-secrets)

Claves obligatorias. No viven en el repositorio:

| Clave | Valor |
| --- | --- |
| `ConnectionStrings:Default` | Cadena de conexión a la BD del paso 1 |
| `Jwt:Secret` | Aleatorio, **al menos 32 bytes** (la API no arranca con menos) |
| `Jwt:Issuer` | Por ejemplo `tecnm-inventario` |
| `Jwt:Audience` | Por ejemplo `tecnm-inventario` |

```bash
API=backend/TecnmInventario.Api.csproj
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>" --project $API
dotnet user-secrets set "Jwt:Secret" "$(openssl rand -base64 64 | tr -d '\n')" --project $API
dotnet user-secrets set "Jwt:Issuer" "tecnm-inventario" --project $API
dotnet user-secrets set "Jwt:Audience" "tecnm-inventario" --project $API
dotnet user-secrets list --project $API    # comprobar las claves (no compartas la salida)
```

En PowerShell, el secreto JWT se puede generar así:

```powershell
$key = New-Object byte[] 64
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
dotnet user-secrets set 'Jwt:Secret' ([Convert]::ToBase64String($key)) --project backend/TecnmInventario.Api.csproj
```

Los user-secrets son de tu usuario en ese equipo: si ya los configuraste antes, salta este paso (los reemplazaría).

### 4. Usuarios de prueba

El hash bcrypt se genera con `backend/tools/PasswordHasher` y se pasa a `psql` como variable. La contraseña la eliges
tú; no se guarda en el repositorio.

```bash
HASH=$(dotnet run --project backend/tools/PasswordHasher -- "<tu-contraseña>" | tail -1)

# Primer administrador: admin_local (rol ADMIN)
docker exec -i tecnm_inventario_db sh -c "psql -U \"\$POSTGRES_USER\" -d \"\$POSTGRES_DB\" -v ON_ERROR_STOP=1 -v hash='$HASH'" < scripts/seed-dev-admin.sql

# Opcional: test_responsable (RESPONSABLE_AREA) y test_usuario (USUARIO_GENERAL), con el mismo hash
docker exec -i tecnm_inventario_db sh -c "psql -U \"\$POSTGRES_USER\" -d \"\$POSTGRES_DB\" -v ON_ERROR_STOP=1 -v hash='$HASH'" < scripts/seed-test-users.sql
```

En PowerShell (con los scripts ya copiados en el paso 2):

```powershell
$hash = dotnet run --project backend/tools/PasswordHasher -- '<tu-contraseña>' | Select-Object -Last 1
docker exec -w /tmp/tecnm/scripts tecnm_inventario_db sh -c ($db + " -v hash='$hash' -f seed-dev-admin.sql")
```

### 5. Arrancar la API y las pantallas

En dos terminales:

```bash
dotnet run --project backend/TecnmInventario.Api.csproj     # API: http://localhost:5112
```

```bash
cd frontend
npm ci
npm run dev                                                  # Pantallas: http://localhost:5173
```

Entra a **http://localhost:5173** con `admin_local`. La SPA llama a `/api` y Vite la envía a la API (mismo origen,
así que las cookies funcionan sin configurar CORS). Si `npm` falla en PowerShell con "la ejecución de scripts está
deshabilitada", usa `npm.cmd`.

Atajo: el CLI tiene un modo **sandbox** (`tecnm sandbox`, o la tecla `S` en el menú) que levanta la BD, la API y las
pantallas juntas.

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
- Los tests `Eval` y `EvalEngine` evalúan el asistente IA. Necesitan la API viva, el modelo y las variables
  `TECNM_EVAL_*`; por eso se excluyen del filtro anterior. Ver [Asistente IA](#asistente-ia-opcional).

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
| `Ia:BaseUrl`, `Ia:AssistantRouting` | appsettings / entorno | No (vacío = asistente apagado) |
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

## Roles

| Rol | Puede |
| --- | --- |
| ADMIN | Todo: usuarios, roles, bajas, historial, reportes, carga masiva, software, compras, mantenimiento (incluido eliminar) |
| TECNICO | Alta, movimiento y asignación de activos; incidentes, tickets, mantenimiento y levantamiento físico |
| RESPONSABLE_AREA | Consulta activos, ubicaciones, incidentes, mantenimientos y reportes; levanta tickets |
| USUARIO_GENERAL | Solo lo suyo: "Mis equipos" (los que tiene asignados) y sus tickets |

La matriz exacta está en `scripts/seed-permissions.sql` y en los scripts `add-*-permission(s).sql`.

---

## Asistente IA (opcional)

**Apagado por defecto.** Corre en local con llama.cpp: los datos no salen a internet. El botón **"Pregúntale"**
solo aparece si el servicio responde (`Ia:BaseUrl`) **y** el rol tiene el permiso `assistant.use`. Si está apagado,
el resto del sistema funciona igual.

- **Carga masiva con IA** ([`specs/bulk-import-ai.spec.md`](specs/bulk-import-ai.spec.md)): convierte un Excel, CSV,
  PDF o foto de un oficio a la plantilla oficial; la persona la revisa y la sube. La IA nunca escribe en la BD.
- **Asistente "Pregúntale"** ([`specs/assistant.spec.md`](specs/assistant.spec.md)): responde con datos actuales
  usando herramientas de solo lectura sobre las consultas existentes, con los permisos del rol del usuario (no genera
  SQL). Recuerda la conversación, explica cómo se hacen las cosas con el manual integrado y muestra qué consultó.
- **Tickets desde el asistente** (RESPONSABLE_AREA y USUARIO_GENERAL): arma un borrador; el ticket solo se crea cuando
  la persona pulsa **Crear ticket** (mismo `POST /api/tickets`, con su validación y auditoría).
- **Protecciones:** lo que cada rol puede consultar lo decide el código, no el prompt; se quitan los caracteres
  invisibles; los datos se tratan como texto; los nombres internos de herramientas no llegan al usuario. Una línea de
  log por pregunta (rol, tiempo, herramientas), sin el texto de la pregunta.

<details>
<summary>Activarlo en desarrollo</summary>

1. Aplica `add-assistant-permission.sql` (ya está en el orden del paso 2) y reinicia la API.
2. Descarga el modelo a `database/models/` y comprueba las huellas SHA256 contra
   [`backend/tools/TecnmCli/AiModel.cs`](backend/tools/TecnmCli/AiModel.cs):

   ```bash
   mkdir -p database/models && cd database/models
   curl -L -O https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/Qwen3.5-2B-Q4_K_M.gguf
   curl -L -O https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/mmproj-F16.gguf
   sha256sum *.gguf
   cd ../..
   ```

   En PowerShell:

   ```powershell
   New-Item -ItemType Directory -Force database/models | Out-Null
   foreach ($f in 'Qwen3.5-2B-Q4_K_M.gguf', 'mmproj-F16.gguf') {
     curl.exe -L -o "database/models/$f" "https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/main/$f"
   }
   Get-FileHash database/models/*.gguf -Algorithm SHA256 | Format-List
   ```

3. Levanta el servicio (perfil `ia` del compose de desarrollo):

   ```bash
   docker compose -f database/docker-compose.yml --env-file database/.env --profile ia up -d ia
   ```

4. Queda en `127.0.0.1:8081`, que es el valor de `Ia:BaseUrl` en `backend/appsettings.Development.json`. Reinicia la
   API y recarga la página: aparece el botón "Pregúntale".

Evaluación del asistente (con la API y el modelo arriba y usuarios de prueba):

```bash
TECNM_EVAL_API=http://localhost:5112/api TECNM_EVAL_ADMIN=<admin>:<contraseña> TECNM_EVAL_USUARIO=<usuario>:<contraseña> \
  dotnet test backend/TecnmInventario.slnx --filter "Category=Eval"
```

</details>

---

## Despliegue en un servidor

Todo lo hace el CLI `tecnm`: genera secretos aleatorios, emite el certificado HTTPS, levanta los contenedores, aplica
el esquema y los scripts, y crea el primer administrador. El instalador lo compila dentro de un contenedor (el
servidor no necesita .NET) y deja el comando `tecnm` disponible en cualquier terminal.

**Windows (PowerShell)** — requiere Docker Desktop con WSL2:

```powershell
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1                     # pregunta lo necesario
powershell -ExecutionPolicy Bypass -File database\instalar.ps1 -HostName <IP-o-nombre>
```

**Linux (Bash)** — requiere Docker Engine con el plugin compose:

```bash
git clone <url-del-repo> tecnm-inventario
cd tecnm-inventario
bash database/instalar.sh                         # pregunta lo necesario
bash database/instalar.sh --host <IP-o-nombre>
```

Los dos revisan Docker, compilan `tecnm`, lo registran, ejecutan `tecnm install` y ofrecen crear el primer
administrador. Volver a ejecutarlos es seguro. `-SoloCli` / `--solo-cli` solo actualiza el comando `tecnm`.

Al terminar:

- **Pantallas:** `https://<IP-o-nombre>:6010` · **API:** `https://<IP-o-nombre>:6011`, detrás de nginx con HTTPS.
  La BD y la IA no tienen puertos publicados.
- Instala el certificado raíz (`database/certs/ca.crt`) en cada equipo para quitar la advertencia: `tecnm cert help`.
- Programa el respaldo diario: `tecnm schedule-backup`.

### Administrar el sistema

`tecnm` (o `tecnm menu`) abre el menú. Mismos comandos en Windows y Linux:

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

Para scripts: ningún comando directo pregunta nada; `--json` escribe un solo objeto; lo que reemplaza datos o
reinicia exige `--yes`. La contraseña nunca va como argumento: `--password-stdin`.

Detalles: [`docs/DESPLIEGUE.md`](docs/DESPLIEGUE.md) (variables obligatorias, proxy, HTTPS) y
[`specs/deployment.spec.md`](specs/deployment.spec.md) (puertos, respaldos, actualizar).

---

## Pendientes conocidos

- Backend: [`plans/pendientes-backend.md`](plans/pendientes-backend.md)
- Frontend: [`plans/pendientes-frontend.md`](plans/pendientes-frontend.md)

## Decisiones y desviaciones de la plantilla

- **Nombre del ensamblado:** se conserva `TecnmInventario.Api` (y su `UserSecretsId`) para no invalidar los user-secrets. El nombre de producto es *TecNM Assets Management*.
- **`backend/Common/`:** capa transversal (autorización, auditoría, middleware, paginación, seguridad, almacenamiento, cliente de IA).
- **`database/`:** infraestructura (`docker-compose.yml`, `docker-compose.prod.yml`, instaladores). Los SQL viven en `database.sql` (raíz) y `scripts/`.
- **`backend/tests/` y `backend/tools/`:** pruebas y utilidades (CLI `tecnm`, `PasswordHasher`).
- **Tailwind v4:** configuración CSS-first (`@theme` en `frontend/src/shared/styles/index.css`); no se usa `tailwind.config.js`.

## Equipo

- Oscar Campos — [@Oscar-Campos-Soria](https://github.com/Oscar-Campos-Soria)
- Erick Garcia — [@Ero-2](https://github.com/Ero-2)
