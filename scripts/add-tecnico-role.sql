-- ============================================================
-- ROL TECNICO Y PERMISOS DE CUENTAS — backend/Modules/Users/specs/users.spec.md
-- Roles con permisos FIJOS (no hay pantallas para editarlos):
--   ADMIN            todos (solo-logincontrol.sql le da cualquier permiso nuevo); además users.import
--                    (alta previa y vinculación desde LoginControl) y users.roles.assign (asignar rol).
--   TECNICO          atiende tickets, incidentes y mantenimientos. Lo asigna un ADMIN desde la app
--                    (PUT /api/users/{id}/role); el login no lo pisa.
--   USUARIO_GENERAL  sin cambios (solo-logincontrol.sql).
-- Idempotente y sin borrar nada: solo INSERT ... ON CONFLICT DO NOTHING. Si el rol TECNICO estaba dado de
-- baja lógica, se reactiva.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-tecnico-role.sql   (antes de solo-logincontrol.sql)
-- Requiere: database.sql, seed-permissions.sql y los scripts de permisos anteriores (scripts/README.md).
-- Reiniciar la API después (caché de permisos por rol, 5 min).
-- ============================================================

SET search_path TO inventario, public;

BEGIN;

INSERT INTO roles (code, name, description) VALUES
  ('TECNICO', 'Técnico', 'Atiende tickets, incidentes y mantenimientos (lo asigna un ADMIN)')
ON CONFLICT (code) DO NOTHING;

UPDATE roles SET is_deleted = false, deleted_at = NULL, deleted_by = NULL
WHERE code = 'TECNICO' AND is_deleted;

INSERT INTO permissions (code, name, description) VALUES
  ('users.import', 'Dar de alta usuarios', 'Alta previa y vinculación de personas del directorio de LoginControl'),
  ('users.roles.assign', 'Asignar rol', 'Asignar el rol TECNICO o USUARIO_GENERAL a una cuenta')
ON CONFLICT (code) DO NOTHING;

INSERT INTO role_permissions (role_id, permission_id)
SELECT r.role_id, p.permission_id
FROM roles r CROSS JOIN permissions p
WHERE r.code = 'ADMIN' AND p.code IN ('users.import', 'users.roles.assign')
ON CONFLICT DO NOTHING;

INSERT INTO role_permissions (role_id, permission_id)
SELECT r.role_id, p.permission_id
FROM roles r CROSS JOIN permissions p
WHERE r.code = 'TECNICO'
  AND p.code IN (
    'tickets.create', 'tickets.manage',
    'incidents.view', 'incidents.create', 'incidents.resolve',
    'maintenance.view', 'maintenance.manage',
    'assets.view', 'components.manage', 'software.manage', 'history.view', 'locations.view',
    'users.view', 'assistant.use', 'assistant.tickets.propose'
  )
ON CONFLICT DO NOTHING;

COMMIT;
