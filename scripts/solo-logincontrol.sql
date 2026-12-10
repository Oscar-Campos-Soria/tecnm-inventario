-- ============================================================
-- SOLO LOGINCONTROL — specs/auth.spec.md
-- El inventario entra solo por LoginControl: sin contraseña, sin registro, sin login directo
-- Google/Microsoft, sin administración de usuarios ni de roles, sin permisos por usuario.
-- Quedan tres roles:
--   ADMIN            correo en Auth:AdminEmails; la API lo recalcula en CADA login (sube o baja).
--   TECNICO          lo asigna un ADMIN desde la app; sus permisos fijos van en add-tecnico-role.sql
--                    y este script no lo toca.
--   USUARIO_GENERAL  todos los demás: tickets.create, locations.view, assistant.use,
--                    assistant.tickets.propose. Sin assets.view: ve "Mis equipos".
-- Para bases existentes. Idempotente: repetirlo no cambia nada ni vuelve a cerrar sesiones.
-- No borra usuarios (tickets, mantenimientos, asignaciones y auditoría apuntan a ellos).
-- Va al final de los scripts de producción (scripts/README.md): deja la matriz exacta aunque
-- un script anterior haya sembrado otra cosa. Reiniciar la API después (caché de permisos).
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/solo-logincontrol.sql
-- Requiere: database.sql, add-auth-sessions.sql, add-sso-auth-source.sql, add-user-permission-grants.sql,
-- add-tecnico-role.sql.
-- ============================================================

SET search_path TO inventario, public;

BEGIN;

INSERT INTO roles (code, name, description) VALUES
  ('ADMIN', 'Administrador', 'Control total del sistema (correo en Auth:AdminEmails)'),
  ('USUARIO_GENERAL', 'Usuario General', 'Levanta tickets y consulta sus equipos')
ON CONFLICT (code) DO NOTHING;

-- 1. Forzar re-login, solo la primera vez: hay algo que migrar (otro rol o una cuenta con
--    contraseña). Va antes de cambiar nada para que la condición vea el estado previo.
UPDATE refresh_tokens SET revoked_at = now()
WHERE revoked_at IS NULL
  AND (EXISTS (SELECT 1 FROM roles WHERE code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL'))
       OR EXISTS (SELECT 1 FROM app_users WHERE auth_source <> 'sso' OR password_hash IS NOT NULL));

-- 2. RESPONSABLE_AREA y cualquier rol creado a mano → USUARIO_GENERAL (TECNICO se conserva).
--    Los ADMIN actuales siguen ADMIN hasta su próximo login, donde Auth:AdminEmails decide.
UPDATE app_users
SET role_id = (SELECT role_id FROM roles WHERE code = 'USUARIO_GENERAL')
WHERE role_id NOT IN (SELECT role_id FROM roles WHERE code IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL'));

DELETE FROM role_permissions rp
USING roles r
WHERE rp.role_id = r.role_id AND r.code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL');

DELETE FROM roles WHERE code NOT IN ('ADMIN', 'TECNICO', 'USUARIO_GENERAL');

-- 3. Sin permisos por usuario. La tabla se conserva vacía mientras la API la lea.
DELETE FROM user_permission_grants;

-- 4. Permisos de administración de usuarios y roles: ya no hay pantallas ni endpoints.
--    users.view se queda (GET /api/users: selectores de asignación del ADMIN).
DELETE FROM role_permissions rp
USING permissions p
WHERE rp.permission_id = p.permission_id
  AND p.code IN ('users.manage', 'users.register', 'roles.manage');

DELETE FROM permissions WHERE code IN ('users.manage', 'users.register', 'roles.manage');

-- 5. Matriz exacta: ADMIN = todos; USUARIO_GENERAL = su conjunto.
INSERT INTO role_permissions (role_id, permission_id)
SELECT r.role_id, p.permission_id
FROM roles r CROSS JOIN permissions p
WHERE r.code = 'ADMIN' AND NOT p.is_deleted
ON CONFLICT DO NOTHING;

DELETE FROM role_permissions rp
USING roles r, permissions p
WHERE rp.role_id = r.role_id
  AND rp.permission_id = p.permission_id
  AND r.code = 'USUARIO_GENERAL'
  AND p.code NOT IN ('tickets.create', 'locations.view', 'assistant.use', 'assistant.tickets.propose');

INSERT INTO role_permissions (role_id, permission_id)
SELECT r.role_id, p.permission_id
FROM roles r CROSS JOIN permissions p
WHERE r.code = 'USUARIO_GENERAL'
  AND p.code IN ('tickets.create', 'locations.view', 'assistant.use', 'assistant.tickets.propose')
ON CONFLICT DO NOTHING;

-- 6. Todas las cuentas son de SSO: sin contraseña (un solo UPDATE cumple
--    app_users_auth_source_hash_chk). welcome_seen = true: la pantalla de bienvenida ya no existe.
UPDATE app_users
SET auth_source = 'sso', password_hash = NULL, welcome_seen = true
WHERE auth_source <> 'sso' OR password_hash IS NOT NULL OR NOT welcome_seen;

-- 7. Vínculos del login directo Google/Microsoft: ya no hay por dónde usarlos.
DELETE FROM user_external_logins WHERE provider IN ('microsoft', 'google');

COMMIT;
