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

> **En desarrollo (diciembre de 2026).** Seguimos haciendo cambios y falta probar el acceso con el LoginControl real.
> Para actualizar: cierra `tecnm`, haz `git pull` y vuelve a ejecutar el instalador; conserva tus datos y tu
> `database/.env.prod`. Instala desde una sola copia del repositorio por equipo.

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

El instalador hace todo sin pedirte datos de acceso; esos se capturan [después de instalar](#después-de-instalar-el-acceso)
(todos entran por LoginControl; no hay usuarios ni contraseñas locales):

1. Revisa Docker y compila el comando `tecnm`.
2. Genera secretos aleatorios y un certificado HTTPS con una CA propia.
3. Levanta la base de datos, la API y las pantallas, y aplica el esquema.
4. **Programa el respaldo automático** (por omisión 02:00 cada 24 h, diferencial con completo el domingo; se configura en `.env.prod`).

Al terminar entra a **https://localhost:6010**. *(Este camino es para usar o desplegar el sistema. Si vas a
programar, ve a [Desarrollo](#desarrollo): ahí no necesitas esta instalación.)* En un servidor, cambia `localhost` por su IP o nombre
(`-HostName <IP-o-nombre>` en Windows, `--host <IP-o-nombre>` en Linux). Volver a ejecutar el instalador es seguro.

> El instalador de Linux todavía no se ha probado en un servidor Linux real.

### Después de instalar: el acceso

Mientras no conectes LoginControl solo se entra desde el servidor: `tecnm` → **E) Acceso al sistema**.
Ese acceso se bloquea al conectar LoginControl, y la sección Administración pasa a pedir su contraseña.

Para que entren los demás, registra el sitio (`https://<host>:6010`) en LoginControl y captura lo que te entregue, más
los correos de quienes administran, en `tecnm` → **V) Editar configuración** (lo valida y lo aplica). A mano, en
`database/.env.prod`:

```env
LOGINCONTROL_BASE_URL=https://<LoginControl>
LOGINCONTROL_MODULE_ID=<id del módulo>
LOGINCONTROL_API_KEY=<clave del módulo>
ADMIN_EMAILS=<correo institucional>,<otro>
```

Si lo editaste a mano, aplícalo con `tecnm start` (no `restart`, que no relee el archivo). `tecnm admin` muestra lo que falte.
`ALLOWED_EMAIL_DOMAINS` ya viene con los dos dominios institucionales.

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
| **Componentes** | RAM, disco y demás piezas de cada equipo, con historial de reemplazos; se cambian solo en mantenimiento |
| **Vale de resguardo** | Cada asignación genera un vale en PDF que el resguardante firma dibujando (en persona o desde su cuenta) o en papel y se sube escaneado; cambios de piezas en mantenimiento piden firmar de nuevo |
| **Adquisiciones** | Proveedores, compras y garantías |
| **Documentos** | Evidencias (PDF, JPG, PNG; máx. 5 MB) en incidentes, tickets, mantenimientos, bajas y compras |
| **Etiquetas QR** | Hoja carta en PDF con las etiquetas de los activos seleccionados |
| **Reportes y dashboard** | Inventario, ubicaciones, incidentes, mantenimientos y licencias en Excel y PDF; alertas de vencidos |
| **Historial** | Bitácora de auditoría y línea de tiempo por activo |
| **Usuarios** | El administrador asigna el rol Técnico; las cuentas nacen al entrar por LoginControl y los administradores salen de `ADMIN_EMAILS` |
| **Avisos por correo** *(opcional)* | Correos de tickets (nuevo, comentario, resuelto) por SMTP. Apagado por defecto (`MAIL_ENABLED=false`; `tecnm mail setup`) |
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
- **Backend** en *vertical slices*: `Modules/<Modulo>/` con `<Modulo>Controller` (delgado), `<Modulo>Service`,
  `<Modulo>DTOs`, `<Modulo>Validators` (FluentValidation) y `specs/`. Los services validan con `IValidationRunner` y
  escriben dentro de `ITransactionRunner`. Sin SQL en código (vistas y funciones en `database.sql`) e idempotencia
  opcional con el header `Idempotency-Key`. Cadena de conexión: `ConnectionStrings:DefaultConnection`.
- **Base de datos primero**: `database.sql` es el esquema autoritativo y EF Core se genera a partir de él.
- **Una escritura de negocio = una transacción** que incluye su registro en `audit_log`, con concurrencia optimista
  por `Version` (409 en conflicto).

| Capa | Tecnología |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core, EF Core (database-first), FluentValidation, ClosedXML, QuestPDF, QRCoder, PdfPig |
| Frontend | Vue 3 (`<script setup lang="ts">`), TypeScript, Vite, Tailwind CSS 4, vue-router |
| Datos | PostgreSQL 18 en Docker |
| IA *(opcional)* | OmniRoute → proveedores externos. Sin modelo local: no hace falta tarjeta de video |
| Autenticación | Cookies HttpOnly + CSRF, JWT solo con el rol, permisos resueltos en el servidor, login solo por LoginControl (cuenta institucional del TecNM) |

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
| Ver o cambiar quién es ADMIN | `tecnm admin` · `tecnm admin --admin-emails a@x.mx,b@x.mx --domains x.mx` (se aplica en el próximo login) |
| Certificado HTTPS | `tecnm cert` · `tecnm cert trust` · `tecnm cert renew --yes` · `tecnm cert help` |
| Programar el respaldo (hora, cada cuántas horas y tipo de `.env.prod`) | `tecnm schedule-backup` (el instalador ya lo hace) |
| Asistente IA | `tecnm ai install` · `status` · `test` · `disable` |
| Hablar con Tecsito en la terminal | `tecnm tecsito` (Esc para salir; mientras LoginControl no esté conectado) |
| API keys de la IA | `tecnm ai keys list` · `add <proveedor>` · `remove <proveedor>` (piden un código de ADMIN: Perfil → Generar código para la CLI) |
| Desarrollar con recarga en caliente | `tecnm sandbox` |
| Datos de prueba | `tecnm sandbox seed` (muestra el avance por tabla) · `tecnm sandbox data` (cuántos hay) · `tecnm sandbox clear --yes` · `tecnm sandbox urls` (cómo entrar como ADMIN y como usuario general) |
| Todo lo demás | `tecnm help` |

Todos los comandos aceptan `--json` (un objeto JSON en stdout) y devuelven códigos de salida estables:
`0` bien · `1` falló · `2` uso incorrecto · `3` falta `--yes` · `4` falta un requisito (Docker, instalación).
Detalle de cada comando: [`specs/deployment.spec.md`](specs/deployment.spec.md).

### Respaldos

`tecnm backup` guarda la base de datos (`pg_dump`, siempre completa: es chica) y los documentos en `database/backups/`, y
conserva los últimos 14 (más el completo del que dependa un diferencial). Los documentos van **completos** o
**diferenciales** (solo lo nuevo desde el último completo, para no escribir todo cada día). Se configura en `database/.env.prod`
(menú → Editar configuración, o a mano y luego `tecnm schedule-backup`):

| Variable | Por omisión | Qué hace |
|---|---|---|
| `BACKUP_START` | `02:00` | Hora del primer respaldo del día (elige una sin gente; con varios sistemas en el servidor, escalónalos: 00:00, 00:30, 01:00…) |
| `BACKUP_EVERY_HOURS` | `24` | Cada cuántas horas desde esa hora: 1, 2, 3, 4, 6, 8, 12 o 24 (`01:00` + `12` = 01:00 y 13:00) |
| `BACKUP_TYPE` | `diferencial` | `completo` (siempre todo) o `diferencial` |
| `BACKUP_FULL_DAY` | `domingo` | Con diferencial, el día del completo (también hay completo si no existe ninguno o el último tiene más de 7 días) |

El instalador lo programa (Programador de tareas en Windows, crontab en Linux); en Windows corre también en batería y,
si el equipo estaba apagado a esa hora, al volver. `tecnm backup --tipo completo` fuerza uno completo. `tecnm status`
avisa si falta o si el último respaldo tiene más de `BACKUP_EVERY_HOURS` + 2 h (Docker debe estar encendido para respaldar).
`tecnm restore` saca un respaldo de seguridad antes de reemplazar los datos; con un diferencial aplica su completo y encima lo nuevo.
**Copia los respaldos también fuera del servidor.**

### Puertos

Por omisión: pantallas `6010`, API `6011`. Con `tecnm ports` (menú **O**) eliges los tres: pantallas, API y base de
datos. La base solo se publica en `127.0.0.1` y únicamente si le das un puerto. El comando valida el rango
(1024-65535), que no se repitan y que estén libres, y reconstruye las pantallas porque llevan el puerto de la API fijo.

---

## Asistente IA (opcional)

**Apagado por defecto.** El botón **"Pregúntale"** solo aparece si el servicio responde (`Ia:BaseUrl`) **y** el rol
tiene el permiso `assistant.use`. Si está apagado, el resto del sistema funciona igual.

> [!WARNING]
> **Aviso de privacidad.** Si lo activas con proveedores externos (OmniRoute → NVIDIA, Google Gemini u otros), los
> **nombres de usuarios**, los **textos** de las preguntas y respuestas y las **imágenes y archivos de la carga
> masiva** se envían a esos terceros. **En esta entrega el asistente queda desactivado** hasta revisar la política de
> privacidad y retención de cada proveedor con la institución.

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

- **Menú:** `tecnm` → **I** → **Claves API**. Pide un **código de un solo uso** que un administrador genera entrando al
  inventario con LoginControl (**Perfil → Generar código para la CLI**; vale 5 minutos) y ahí se ven (enmascaradas),
  agregan, cambian y quitan las claves.
- **Sin menú:**

  ```bash
  printf '%s\n%s\n' '<contraseña-admin>' '<api-key>' \
    | tecnm ai keys add openai --model gpt-4o-mini --admin <usuario> --password-stdin
  ```

  `--model` solo hace falta con proveedores distintos de NVIDIA y Gemini.

Las claves quedan en el volumen de OmniRoute, nunca en el repositorio. OmniRoute solo devuelve las claves
enmascaradas, así que ni siquiera un administrador puede volver a verlas completas.
Antes de encenderlo con datos institucionales reales, lee el [aviso de privacidad](#asistente-ia-opcional) de arriba.

---

## Roles

| Rol | Puede |
| --- | --- |
| `ADMIN` | Todo: bajas, historial, reportes, carga masiva, software, compras, mantenimiento, tickets de todos y asignar el rol Técnico |
| `TECNICO` | Atiende: ve y gestiona todos los tickets, incidentes y mantenimientos (sin borrarlos); ve activos, componentes, software, historial y ubicaciones |
| `USUARIO_GENERAL` | Solo lo suyo: crea tickets, "Mis equipos", ubicaciones y el asistente |

La cuenta se crea sola en el primer login por LoginControl. En cada entrada, un correo (de un dominio permitido) que
está en `ADMIN_EMAILS` es ADMIN; quien era ADMIN y ya no está pasa a USUARIO_GENERAL; un TECNICO o USUARIO_GENERAL
conserva su rol. El rol Técnico lo asigna un ADMIN en **Usuarios** (`/users`). Los permisos de cada rol son fijos (sin
pantalla para editarlos): los deja exactos `scripts/solo-logincontrol.sql`, el último script.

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
desarrollo (puerto 5433), le aplica el esquema y los scripts, configura el **simulador de LoginControl** de la API
(`Auth:LoginControl:DevStub`, solo Development) y le pasa a la API sus secretos por variables de entorno. No hay
user-secrets que configurar y **no hay cuentas con contraseña**: al arrancar imprime dos URLs de entrada
(también con `tecnm sandbox urls`): `http://localhost:5173/api/modules/dev-launch?email=admin@test.local` (ADMIN) y
`...?email=usuario@test.local` (USUARIO_GENERAL; cualquier otro correo `@test.local` también). Si tienes un LoginControl
de pruebas, pon `SANDBOX_LOGINCONTROL_BASE_URL`, `SANDBOX_LOGINCONTROL_MODULE_ID` y `SANDBOX_LOGINCONTROL_API_KEY` en
`database/.env` y se usa ese en lugar del simulador.

**Entrar en 3 pasos:** (1) `tecnm sandbox` (o `dotnet run --project backend/tools/TecnmCli -- sandbox`); (2) abre http://localhost:5173;
(3) en la pantalla de inicio, recuadro **Modo prueba — solo desarrollo**: **Entrar como administrador** (`admin@test.local`) o
**Entrar como usuario general** (`usuario@test.local`). Cierra sesión y entra con el otro cuando quieras. Sale del simulador de
LoginControl de la API (`appsettings.Development.json`, `Auth:LoginControl:DevStub`); en producción ese recuadro no existe.

**Probar el rol Técnico:** entra una vez con otro correo de prueba (p. ej.
`http://localhost:5173/api/modules/dev-launch?email=tecnico@test.local`) para que se cree la cuenta; cierra sesión,
entra como administrador, ve a **Usuarios** y cámbiale el rol a Técnico; vuelve a entrar con `tecnico@test.local`.
El correo (`Mail:Enabled`) y la IA (`Ia:BaseUrl`) están apagados en desarrollo; el sistema funciona igual sin ellos.

```bash
tecnm sandbox            # BD de desarrollo + API :5112 + pantallas :5173 (Enter detiene)
tecnm sandbox seed       # 100,000 activos, tickets, incidentes, mantenimientos, licencias, compras… falsos (SBX)
tecnm sandbox clear --yes
```

Los datos de prueba se generan dentro de Postgres, solo en la **base de desarrollo** (nunca en producción), y el
borrado no toca los activos reales. Probado con .NET 10.0.400 y Node 22.23.

**Del cambio a producción:** cuando algo funciona en el sandbox, en el servidor haces `git pull` y
`tecnm update --yes` (respalda, reconstruye las imágenes y reinicia).

<details>
<summary><b>Instalación manual para desarrollo (sin sandbox)</b></summary>

Para trabajar la API a mano o entender qué hace el sandbox. Puertos: BD en `127.0.0.1:5433`, API en
`http://localhost:5112`, pantallas en `http://localhost:5173`. Todos los comandos se ejecutan desde la raíz del repo.

**1. Base de datos.** Copia la plantilla y define `POSTGRES_USER`, `POSTGRES_DB` y `POSTGRES_PASSWORD`
(`database/.env` no se versiona). El contenedor se llama `tecnm_inventario_db`.

```bash
[ -f database/.env ] || cp database/.env.example database/.env     # edita POSTGRES_PASSWORD
docker compose -f database/docker-compose.yml --env-file database/.env up -d
```

**2. Esquema y scripts SQL.** El orden autoritativo está en [`scripts/README.md`](scripts/README.md). Todos son
idempotentes:

| # | Script | Nota |
| --- | --- | --- |
| 1 | `database.sql` (raíz) | Esquema completo |
| 2 | `seed-database.sql` | Catálogos |
| 3 | `seed-permissions.sql` | Matriz de permisos |
| 4 | `seed-documents.sql` | Tabla y reglas de documentos |
| 5 | `add-procurement-permission.sql` | |
| 6 | `add-incidents-permissions.sql` | |
| 7 | `seed-users-view-permission.sql` | |
| 8 | `add-auth-sessions.sql` | Sesiones y vínculo con LoginControl |
| 9 | `add-logincontrol-provider.sql` | **Nuevo.** Login central TecNM (provider `logincontrol`) |
| 10 | `add-tickets.sql` | Mesa de ayuda |
| — | `add-maintenance-fields.sql` | **OBSOLETO: no ejecutar** (lo sustituye `add-maintenance-workflow.sql`) |
| 11 | `add-inventory-counts.sql` | Levantamiento físico |
| 12 | `add-admin-permissions.sql` | |
| 13 | `add-user-permission-grants.sql` | **Nuevo.** Permisos delegados a una persona, con vencimiento |
| 14 | `add-locations-view-permission.sql` | |
| 15 | `add-assistant-permission.sql` | |
| 16 | `add-assistant-ticket-permission.sql` | |
| 18 | `deactivate-system-account.sql` | |
| 20 | `add-app-users-lower-indexes.sql` | |
| 21 | `add-license-user-assignments.sql` | **Nuevo.** Licencias por equipo o por persona |
| 22 | `add-maintenance-workflow.sql` | Flujo de mantenimiento |
| 23 | `add-maintenance-permissions.sql` | |
| 24 | `add-sso-auth-source.sql` | **Nuevo.** Cuentas SSO sin contraseña (alta por LoginControl) |
| — | `seed-locations-demo.sql` | OPCIONAL, solo desarrollo: árbol de ejemplo |
| — | `seed-assistant-demo.sql` | OPCIONAL, solo desarrollo: fabricantes y modelos de ejemplo |
| 25 | `add-central-session.sql`, `add-cli-auth-codes.sql` | Sesión central de LoginControl y códigos de un solo uso de la CLI |
| 26 | `add-mail-outbox.sql` | Bandeja de salida del correo (sin uso con el correo apagado) |
| 27 | `add-timeline-views-and-row-locks.sql` | Vistas de línea de tiempo y bloqueo de fila del activo. **Antes de desplegar la API** |
| 28 | `add-tecnico-role.sql` | **Nuevo.** Rol TECNICO y permisos `users.import`, `users.roles.assign` |
| 29 | `solo-logincontrol.sql` | **Siempre el último.** Matriz fija de ADMIN, TECNICO y USUARIO_GENERAL; bajas lógicas auditadas, sin borrar filas (excepciones en el script) |
| — | `check-migracion-logincontrol.sql` | Solo lectura: qué le falta a una BD existente y qué cambiaría `solo-logincontrol.sql` |

Linux o macOS (Bash). Aplica los obligatorios en ese orden, leído de `scripts/README.md` para no duplicarlo:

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

Windows (PowerShell). Los scripts se copian al contenedor, porque por tubería PowerShell 5.1 daña los acentos. Este
bucle aplica también los dos opcionales de demo:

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

**3. Secretos de la API (user-secrets).** Cuatro claves obligatorias; no viven en el repositorio:

| Clave | Valor |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Cadena de conexión a la BD del paso 1 |
| `Jwt:Secret` | Aleatorio, **al menos 32 bytes** (la API no arranca con menos) |
| `Jwt:Issuer` | Por ejemplo `tecnm-inventario` |
| `Jwt:Audience` | Por ejemplo `tecnm-inventario` |

```bash
API=backend/TecnmInventario.Api.csproj
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>" --project $API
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

**4. Entrada por LoginControl.** No hay usuarios con contraseña. En desarrollo la API simula LoginControl: con user-secrets
(`dotnet user-secrets set ... --project $API`) pon `Auth:LoginControl:DevStub=true`, `Auth:LoginControl:BaseUrl=http://localhost:5112`,
un `Auth:LoginControl:ModuleId` (GUID), una `Auth:LoginControl:ApiKey` cualquiera, `Auth:AllowedEmailDomains:0=test.local` y
`Auth:AdminEmails:0=admin@test.local`. (Con `tecnm sandbox` todo esto ya viene puesto.)

**5. Arrancar la API y las pantallas**, en dos terminales:

```bash
dotnet run --project backend/TecnmInventario.Api.csproj     # API: http://localhost:5112
```

```bash
cd frontend
npm ci
npm run dev                                                  # Pantallas: http://localhost:5173
```

Entra con **http://localhost:5173/api/modules/dev-launch?email=admin@test.local** (ADMIN; otro correo `@test.local` entra como usuario general). La SPA llama a `/api` y Vite la envía a la API (mismo origen,
así que las cookies funcionan sin configurar CORS).

</details>

<details>
<summary><b>Pruebas</b></summary>

**Backend** (desde la raíz):

```bash
REQUIRE_DOCKER_TESTS=1 dotnet test backend/TecnmInventario.slnx --filter "Category!=Eval&Category!=EvalEngine"
```

- Unos **760 casos**, rápidos (en memoria) y de integración. Los de integración levantan un PostgreSQL real con Testcontainers, así que **necesitan Docker**.
- Con `REQUIRE_DOCKER_TESTS=1` fallan en lugar de omitirse si no hay Docker (lo usa el CI).
- Solo la suite rápida en memoria:
  `dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration&Category!=Eval&Category!=EvalEngine"`.
- Los tests `Eval` y `EvalEngine` evalúan el asistente IA y necesitan la API viva, OmniRoute y las variables
  `TECNM_EVAL_*`. Ver [`backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md`](backend/tests/TecnmInventario.Api.Tests/Eval/Engine/README.md).

**Frontend** (desde `frontend/`):

```bash
npm test           # lógica pura de varios módulos (97 casos)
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
| `ConnectionStrings:DefaultConnection` | user-secrets / entorno | Sí |
| `Jwt:Secret` | user-secrets / entorno | Sí (mín. 32 bytes) |
| `Jwt:Issuer`, `Jwt:Audience` | user-secrets / entorno | Sí |
| `AllowedHosts` | entorno | Sí fuera de Development (no puede ser `*` ni vacío) |
| `Auth:CookieSecure` | appsettings / entorno | Debe ser `true` fuera de Development |
| `Auth:SpaBaseUrl` | appsettings / entorno | Sí (destino de la redirección tras entrar por LoginControl) |
| `Auth:AllowedEmailDomains` | entorno (`ALLOWED_EMAIL_DOMAINS`, separados por comas) | Sí con LoginControl: fuera de esos dominios no se liga ni se crea ninguna cuenta |
| `ForwardedHeaders:KnownProxies`, `KnownNetworks` | entorno | Detrás de un proxy inverso |
| `Cors:AllowedOrigins` | entorno | Si pantallas y API están en orígenes distintos (producción) |
| `Security:RateLimiting:*`, `Security:SessionValidation:CacheSeconds` | appsettings / entorno | No (hay valores por defecto) |
| `Storage:LocalPath`, `Storage:MaxFileSizeBytes` | appsettings / entorno | No (por defecto `storage/documents` y 5 MB) |
| `Maintenance:ScheduleWindowDays`, `Tickets:AutoCloseDays` | appsettings | No |
| `Ia:BaseUrl`, `Ia:Model`, `Ia:AssistantRouting` | appsettings / entorno | No (vacío = asistente apagado) |
| `Ia:ApiKey` | user-secrets / entorno (`IA_API_KEY`) | Sí si hay asistente (la crea `tecnm ai install`) |
| `Auth:LoginControl:BaseUrl`, `ModuleId`, `ApiKey` | entorno (`LOGINCONTROL_*`) | Sí: es el único acceso. Con `BaseUrl`, fuera de Development exige `https`, `ModuleId` y `ApiKey` |
| `Auth:AdminEmails` | entorno (`ADMIN_EMAILS`, separados por comas) | Correos (de un dominio permitido) con rol ADMIN en cada login por LoginControl; quien sale de la lista baja a `USUARIO_GENERAL`; TECNICO y USUARIO_GENERAL se respetan (cada cambio se audita). El alta de cuentas es siempre automática y exige `Auth:AllowedEmailDomains` |
| `Mail:Enabled`, `Mail:Host`, `Mail:Port`, `Mail:User`, `Mail:From`, `Mail:HelpdeskAddress` | entorno (`MAIL_*`) | No (apagado por defecto; `tecnm mail setup`) |
| `Mail:Password` | entorno (`MAIL_PASSWORD`, en `.env.prod`) | Sí si el correo está encendido |
| `Auth:LoginControl:DevStub` | solo Development | LoginControl falso en el propio backend. Con `BaseUrl=http://localhost:5112`, un `ModuleId` GUID y una `ApiKey` cualquiera, abre `http://localhost:5173/api/modules/dev-launch?email=alguien@<dominio-permitido>`. El backend no arranca con esto fuera de Development |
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
| No sé si todo está bien | `tecnm status`: muestra cada servicio, el certificado, el último respaldo y su programación |

---

## Estructura del repositorio

```text
├── backend/        # API REST: Common / Core / Data / Modules/<Modulo>
│   ├── Modules/Assistant/    # asistente IA: herramientas de solo lectura, orquestación, manual (RAG)
│   ├── tests/                # xUnit (en memoria + Testcontainers con PostgreSQL real)
│   └── tools/                # CLI tecnm (despliegue) y PasswordHasher
├── frontend/       # SPA Vue 3: app / modules / shared, rutas por módulo
├── database/       # docker-compose (desarrollo y producción) e instaladores
├── scripts/        # SQL de seeds y permisos, idempotentes (orden en scripts/README.md)
├── specs/          # Especificaciones transversales (despliegue, health); las de módulo: backend/Modules/<Modulo>/specs/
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

Especificación: [`backend/Modules/Maintenance/specs/maintenance.spec.md`](backend/Modules/Maintenance/specs/maintenance.spec.md).

</details>

---

## Contribuir

El trabajo sigue el flujo ODD + SDD del [template institucional TecNM](https://github.com/RubenTecNM/TecNM_Project_Template):
primero una especificación (`backend/Modules/<Modulo>/specs/`), después el código. Antes de proponer un cambio lee
[`CONTRIBUTING.md`](CONTRIBUTING.md) y [`AGENTS.md`](AGENTS.md); este último tiene las reglas obligatorias.

Para activar el hook de seguridad: `git config core.hooksPath .githooks`.

Pendientes conocidos: [backend](plans/pendientes-backend.md) · [frontend](plans/pendientes-frontend.md).

## Decisiones y desviaciones de la plantilla

- **Nombre del ensamblado:** se conserva `TecnmInventario.Api` (y su `UserSecretsId`) para no invalidar los user-secrets. El nombre de producto es *TecNM Assets Management*.
- **`backend/Common/`:** capa transversal (autorización, auditoría, middleware, paginación, seguridad, almacenamiento, cliente de IA).
- **`database/`:** infraestructura (`docker-compose.yml`, `docker-compose.prod.yml`, instaladores). Los SQL viven en `database.sql` (raíz) y `scripts/`.
- **`backend/tests/` y `backend/tools/`:** pruebas y utilidades (CLI `tecnm`, `PasswordHasher`).
- **Tailwind v4:** configuración CSS-first (`@theme` en `frontend/src/shared/styles/index.css`); no se usa `tailwind.config.js`.

## Equipo

- Oscar Campos: [@Oscar-Campos-Soria](https://github.com/Oscar-Campos-Soria)
- Erick Garcia: [@Ero-2](https://github.com/Ero-2)
