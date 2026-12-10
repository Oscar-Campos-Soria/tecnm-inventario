-- ============================================================
-- SOLO LECTURA — qué le falta a una BD existente para esta versión y qué cambiaría solo-logincontrol.sql.
-- No es un paso de instalación (no va en el bloque de órdenes de scripts/README.md): corre en una transacción
-- READ ONLY y termina con ROLLBACK. Funciona también sobre una BD anterior a estos cambios (no toca columnas
-- que podrían no existir todavía).
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/check-migracion-logincontrol.sql
-- ============================================================

BEGIN READ ONLY;
SET search_path TO inventario, public;

\echo '== 1. Esquema (false = falta: aplicar database.sql y los scripts de scripts/README.md)'
SELECT item, ok FROM (VALUES
  ('app_users.auth_source',                   EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'inventario' AND table_name = 'app_users' AND column_name = 'auth_source')),
  ('app_users.welcome_seen',                  EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'inventario' AND table_name = 'app_users' AND column_name = 'welcome_seen')),
  ('refresh_tokens.central_session_id',       EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'inventario' AND table_name = 'refresh_tokens' AND column_name = 'central_session_id')),
  ('tabla user_permission_grants',            to_regclass('inventario.user_permission_grants') IS NOT NULL),
  ('tabla cli_auth_codes',                    to_regclass('inventario.cli_auth_codes') IS NOT NULL),
  ('tabla mail_outbox',                       to_regclass('inventario.mail_outbox') IS NOT NULL),
  ('vista v_asset_timeline_refs',             to_regclass('inventario.v_asset_timeline_refs') IS NOT NULL),
  ('vista v_incident_timeline_refs',          to_regclass('inventario.v_incident_timeline_refs') IS NOT NULL),
  ('función lock_asset_row(bigint)',          to_regprocedure('inventario.lock_asset_row(bigint)') IS NOT NULL),
  ('función lock_software_license(bigint)',   to_regprocedure('inventario.lock_software_license(bigint)') IS NOT NULL),
  ('CHECK provider acepta logincontrol',      EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'inventario.user_external_logins'::regclass AND pg_get_constraintdef(oid) LIKE '%logincontrol%')),
  ('rol TECNICO vigente',                     EXISTS (SELECT 1 FROM roles WHERE code = 'TECNICO' AND NOT is_deleted)),
  ('permiso users.import',                    EXISTS (SELECT 1 FROM permissions WHERE code = 'users.import' AND NOT is_deleted)),
  ('permiso users.roles.assign',              EXISTS (SELECT 1 FROM permissions WHERE code = 'users.roles.assign' AND NOT is_deleted)),
  ('sin roles vigentes fuera de los tres',    NOT EXISTS (SELECT 1 FROM roles WHERE NOT is_deleted AND code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL'))),
  ('sin cuentas con contraseña',              NOT EXISTS (SELECT 1 FROM app_users WHERE password_hash IS NOT NULL))
) AS t(item, ok);

\echo '== 2. Cuentas por rol (roles dados de baja incluidos)'
SELECT r.code AS rol, r.is_deleted AS rol_de_baja, count(u.user_id) AS cuentas
FROM roles r LEFT JOIN app_users u ON u.role_id = r.role_id
GROUP BY r.code, r.is_deleted ORDER BY r.code;

\echo '== 3. Lo que cambiaría solo-logincontrol.sql (0 = nada pendiente)'
SELECT que, filas FROM (VALUES
  ('cuentas de RESPONSABLE_AREA u otro rol que pasarían a USUARIO_GENERAL',
     (SELECT count(*) FROM app_users u JOIN roles r ON r.role_id = u.role_id WHERE r.code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL'))),
  ('roles que se darían de baja lógica',
     (SELECT count(*) FROM roles WHERE NOT is_deleted AND code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL'))),
  ('delegaciones vigentes que se darían de baja lógica',
     (SELECT count(*) FROM user_permission_grants WHERE NOT is_deleted)),
  ('permisos users.manage/users.register/roles.manage que se darían de baja',
     (SELECT count(*) FROM permissions WHERE NOT is_deleted AND code IN ('users.manage', 'users.register', 'roles.manage'))),
  ('cuentas a las que se les vaciaría la contraseña',
     (SELECT count(*) FROM app_users WHERE password_hash IS NOT NULL)),
  ('refresh tokens vigentes (se revocan si hay algo que migrar)',
     (SELECT count(*) FROM refresh_tokens WHERE revoked_at IS NULL)),
  ('vínculos microsoft/google (se conservan sin uso)',
     (SELECT count(*) FROM user_external_logins WHERE provider IN ('microsoft', 'google')))
) AS t(que, filas);

\echo '== 4. Filas de role_permissions que solo-logincontrol.sql quitaría (TECNICO / USUARIO_GENERAL fuera de la matriz fija)'
WITH matriz(role_code, permission_code) AS (VALUES
  ('USUARIO_GENERAL', 'tickets.create'), ('USUARIO_GENERAL', 'locations.view'),
  ('USUARIO_GENERAL', 'assistant.use'), ('USUARIO_GENERAL', 'assistant.tickets.propose'),
  ('TECNICO', 'tickets.create'), ('TECNICO', 'tickets.manage'),
  ('TECNICO', 'incidents.view'), ('TECNICO', 'incidents.create'), ('TECNICO', 'incidents.resolve'),
  ('TECNICO', 'maintenance.view'), ('TECNICO', 'maintenance.manage'),
  ('TECNICO', 'assets.view'), ('TECNICO', 'components.manage'), ('TECNICO', 'software.manage'),
  ('TECNICO', 'history.view'), ('TECNICO', 'locations.view'), ('TECNICO', 'users.view'),
  ('TECNICO', 'assistant.use'), ('TECNICO', 'assistant.tickets.propose'))
SELECT r.code AS rol, p.code AS permiso
FROM role_permissions rp JOIN roles r ON r.role_id = rp.role_id JOIN permissions p ON p.permission_id = rp.permission_id
WHERE r.code IN ('TECNICO', 'USUARIO_GENERAL')
  AND NOT EXISTS (SELECT 1 FROM matriz m WHERE m.role_code = r.code AND m.permission_code = p.code)
ORDER BY 1, 2;

ROLLBACK;
