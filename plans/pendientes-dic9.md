# Pendientes tras la revisión de la rama de Ero-2 (9 de diciembre)

Origen: revisión de `master..equipo/master` (13 commits: solo LoginControl, permisos fijos por rol, plantilla
Modules + Service, correo SMTP, Tecsito, alta previa) y correcciones C1–C6 en `revision/ero2-dic9`.

## Decisiones tomadas (no reabrir)

- D1: si LoginControl no responde (red, timeout, 5xx, 429), la sesión se conserva hasta su vencimiento central; solo
  401/403/404 revocan. Sin cuenta de emergencia.
- D2: tres roles con permisos fijos (ADMIN, TECNICO, USUARIO_GENERAL); el ADMIN asigna TECNICO o USUARIO_GENERAL;
  ADMIN solo por `ADMIN_EMAILS`.
- D3: `axios` se queda (versión exacta: pendiente de fijar, ver abajo).
- D4: `users.import` y `users.roles.assign`, solo ADMIN.
- D5: `solo-logincontrol.sql` sin borrados; excepciones documentadas: vaciar `password_hash` y quitar de
  `role_permissions` lo que sobra a TECNICO/USUARIO_GENERAL (auditado).
- D6: solo los correos de dominios permitidos cuentan para ADMIN.
- D7: correo corregido y apagado en la entrega.
- D8: Tecsito sin cambios de esquema.

## Pendientes

1. **Retención de `mail_outbox`.** Guarda destinatario, asunto y cuerpo (nombre del solicitante, descripción y
   solución del ticket) sin fecha de purga. Propuesta: tarea diaria que vacíe `body` de los enviados con más de N días
   (o los marque) sin borrar filas (regla 20), y documentar N en `docs/DESPLIEGUE.md`. Además: no encolar avisos para
   solicitantes inactivos o borrados (`TicketMail.ToRequesterAsync`), y bloquear filas (`FOR UPDATE SKIP LOCKED`) si
   algún día hay más de una réplica de la API.
2. **Tecsito: columna de origen (D8, pospuesto).** Hoy un ticket de Tecsito se reconoce por la marca
   `[Creado con Tecsito]` en la descripción (`AssistantService.TicketTag`; frontend `assistant/ticketWizard.ts`), que
   cualquiera puede escribir a mano y falsear la métrica del resumen. Si se decide, sería (y habría que mapearla en
   `Ticket`, `CreateTicketCommand` y el DbContext, con script idempotente):
   ```sql
   ALTER TABLE inventario.tickets
       ADD COLUMN IF NOT EXISTS source varchar(20) NOT NULL DEFAULT 'WEB'
       CONSTRAINT ck_tickets_source CHECK (source IN ('WEB', 'TECSITO'));
   ```
3. **`AssetsService.CreateAssetAssignmentAsync` sin `AssetRowLock` (regla 19).** Pasa el activo a ASIGNADO según
   "sin asignación activa", compara `ExpectedVersion` antes de abrir la transacción y no bloquea el activo. Hueco
   anterior al refactor (no es regresión). Corrección: abrir la transacción, `AssetRowLock.LockAsync` primero,
   recargar, comparar versión y solo entonces contar asignaciones; test de carrera de dos asignaciones simultáneas.
4. **Fijar la versión exacta de `axios`** en `frontend/package.json` (hoy `^1.22.0`) cuando se confirme con Ero-2 (D3).
5. **Deuda BAJO del informe de revisión:**
   - `AssetsController` llama a `WarrantiesService` e `IncidentsService` (regla 3 actualizada lo permite; valorar
     moverlo al `AssetsService`).
   - `CliController` usa la política `users.view` para "es ADMIN" (`POST /api/cli/codes`); un permiso propio
     (`cli.codes`) con script y test de 403 sería más claro.
   - `GET /api/assistant/briefing` sin `[Authorize(Policy)]` propia (el control de técnico está en el service).
   - El directorio de LoginControl expone matrícula, carrera y semestre; el cliente no limita el tamaño de la
     respuesta ni hay límite de peticiones en `/api/users/directory`.
   - `CsrfMiddleware` exime `/api/auth/login`, ruta que solo existe en el arnés de tests.
   - Fuera de Development, sin `Auth:LoginControl:BaseUrl` la API arranca pero nadie puede entrar.
   - La CLI escribe secretos y luego aplica `chmod 600` (`DeployLogic.WriteSecret`): crear el archivo ya con 0600.
   - El código de un solo uso de la CLI no tiene límite de intentos en el servidor (es un control de proceso: quien
     corre la CLI ya tiene acceso a `.env.prod`).
   - Datos de prueba con dominios reales en tests (`juan.perez@tecnm.mx`, `*@monclova.tecnm.mx` en
     `CentralLoginTests.cs`; venían de master y C3a añadió casos con el mismo arnés): pasarlos a `@test.local`
     (regla 18).
   - `npm audit`: vite 8.3.0–8.3.2 (servidor de desarrollo) tiene avisos; actualizar con `npm audit fix` y probar.
6. **LoginControl real:** registrar el módulo y probar contra una instancia real (alta, rol por `ADMIN_EMAILS`,
   validación de sesión, directorio).
