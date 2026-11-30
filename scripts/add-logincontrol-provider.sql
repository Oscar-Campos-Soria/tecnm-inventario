-- ============================================================
-- LOGIN CENTRAL (LoginControl) — specs/auth.spec.md, sección "LoginControl"
-- user_external_logins acepta provider = 'logincontrol' (subject = UUID del usuario en LoginControl).
-- Idempotente: seguro de re-ejecutar.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-logincontrol-provider.sql
-- Requiere: add-auth-sessions.sql.
-- ============================================================

SET search_path TO inventario, public;

ALTER TABLE user_external_logins DROP CONSTRAINT IF EXISTS user_external_logins_provider_check;
ALTER TABLE user_external_logins ADD CONSTRAINT user_external_logins_provider_check
  CHECK (provider IN ('microsoft','google','logincontrol'));
