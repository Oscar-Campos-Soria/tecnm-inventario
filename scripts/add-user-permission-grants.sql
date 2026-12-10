-- ============================================================
-- PERMISOS DELEGADOS A UN USUARIO — SIN USO desde solo-logincontrol.sql
-- Ya no se conceden permisos por usuario (solo-logincontrol.sql da de baja lógica las vigentes). Se crea solo
-- porque la API aún la lee; borrarla cuando el código deje de mapearla.
-- Idempotente: seguro de re-ejecutar.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-user-permission-grants.sql
-- Requiere: database.sql, seed-permissions.sql.
-- ============================================================

SET search_path TO inventario, public;

CREATE TABLE IF NOT EXISTS user_permission_grants (
  user_permission_grant_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  user_id        bigint NOT NULL REFERENCES app_users(user_id),
  permission_id  bigint NOT NULL REFERENCES permissions(permission_id),
  expires_at     timestamptz,
  notes          varchar(300),
  created_at     timestamptz NOT NULL DEFAULT now(), created_by bigint REFERENCES app_users(user_id),
  updated_at     timestamptz NOT NULL DEFAULT now(), updated_by bigint REFERENCES app_users(user_id),
  is_deleted     boolean NOT NULL DEFAULT false, deleted_at timestamptz, deleted_by bigint REFERENCES app_users(user_id),
  version        integer NOT NULL DEFAULT 1
);

COMMENT ON TABLE user_permission_grants IS
'Sin uso: ya no se conceden permisos por usuario (solo-logincontrol.sql da de baja las vigentes). Se conserva mientras la API la lea.';

-- Una sola delegación vigente (no borrada) por usuario y permiso.
CREATE UNIQUE INDEX IF NOT EXISTS ux_user_permission_grants_active
  ON user_permission_grants (user_id, permission_id) WHERE NOT is_deleted;

DROP TRIGGER IF EXISTS trg_user_permission_grants_version ON user_permission_grants;
CREATE TRIGGER trg_user_permission_grants_version
BEFORE UPDATE ON user_permission_grants
FOR EACH ROW EXECUTE FUNCTION touch_version();

DROP TRIGGER IF EXISTS trg_user_permission_grants_soft_delete ON user_permission_grants;
CREATE TRIGGER trg_user_permission_grants_soft_delete
BEFORE UPDATE ON user_permission_grants
FOR EACH ROW EXECUTE FUNCTION prevent_invalid_soft_delete();
