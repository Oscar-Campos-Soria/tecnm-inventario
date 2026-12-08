-- ============================================================
-- CÓDIGOS DE UN SOLO USO PARA LA CLI `tecnm` — specs/auth.spec.md ("Código para la CLI")
-- Un ADMIN (sesión normal, entró por LoginControl) genera un código de 8 caracteres desde su perfil; la CLI,
-- que corre en el servidor, lo canjea una vez (hash SHA-256, vigencia de 5 minutos). Nunca se guarda el código.
-- Idempotente: seguro de re-ejecutar.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-cli-auth-codes.sql
-- Requiere: seed-database.sql (app_users).
-- ============================================================

SET search_path TO inventario, public;

CREATE TABLE IF NOT EXISTS cli_auth_codes (
  cli_auth_code_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  user_id          bigint NOT NULL REFERENCES app_users(user_id),
  code_hash        char(64) NOT NULL UNIQUE,
  expires_at       timestamptz NOT NULL,
  used_at          timestamptz,
  created_at       timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_cli_auth_codes_user ON cli_auth_codes(user_id);
