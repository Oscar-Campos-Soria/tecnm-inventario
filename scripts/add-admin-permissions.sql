-- ============================================================
-- PERMISO DE ADMINISTRACIÓN: history.view (solo ADMIN)
-- (users.manage se eliminó con el login solo por LoginControl: solo-logincontrol.sql)
-- Idempotente: seguro de re-ejecutar (ON CONFLICT DO NOTHING).
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-admin-permissions.sql
-- ============================================================

SET search_path TO inventario, public;

INSERT INTO permissions (code, name, description) VALUES
  ('history.view', 'Consultar historial',  'Ver la bitácora de auditoría y la línea de tiempo de los activos')
ON CONFLICT (code) DO NOTHING;

INSERT INTO role_permissions (role_id, permission_id)
SELECT r.role_id, p.permission_id
FROM roles r
CROSS JOIN permissions p
WHERE r.code = 'ADMIN'
  AND p.code = 'history.view'
ON CONFLICT DO NOTHING;
