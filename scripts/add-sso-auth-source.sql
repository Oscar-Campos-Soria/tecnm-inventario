-- Alta automática por LoginControl (specs/alta-automatica-logincontrol.design.md).
-- Un usuario creado por SSO no tiene contraseña: se distingue con auth_source
-- y se le permite password_hash NULL. welcome_seen controlaba la pantalla de
-- primer ingreso, ya eliminada (columna sin uso; ver solo-logincontrol.sql). Idempotente.

SET search_path TO inventario;

ALTER TABLE app_users
    ADD COLUMN IF NOT EXISTS auth_source varchar(16) NOT NULL DEFAULT 'password';

-- Los usuarios existentes no vuelven a ver ninguna pantalla de bienvenida.
ALTER TABLE app_users
    ADD COLUMN IF NOT EXISTS welcome_seen boolean NOT NULL DEFAULT true;

-- Un usuario de SSO no trae contraseña.
ALTER TABLE app_users
    ALTER COLUMN password_hash DROP NOT NULL;

-- Coherencia: contraseña <=> tiene hash; sso <=> sin hash.
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'app_users_auth_source_hash_chk'
          AND conrelid = 'inventario.app_users'::regclass
    ) THEN
        ALTER TABLE app_users ADD CONSTRAINT app_users_auth_source_hash_chk CHECK (
            (auth_source = 'password' AND password_hash IS NOT NULL)
            OR (auth_source = 'sso' AND password_hash IS NULL)
        );
    END IF;
END $$;
