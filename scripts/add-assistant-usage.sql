-- ============================================================
-- USO DEL ASISTENTE (Tecsito): una fila por pregunta, sin el texto de la pregunta ni de la respuesta (privacidad).
-- created_at es la fecha de la pregunta. Idempotente: seguro de re-ejecutar.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-assistant-usage.sql
-- ============================================================

SET search_path TO inventario, public;

CREATE TABLE IF NOT EXISTS assistant_usage (
  usage_id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  user_id         bigint NOT NULL REFERENCES app_users(user_id),
  role_code       varchar(40) NOT NULL,
  tokens          integer NOT NULL DEFAULT 0,
  model           varchar(120),
  tools           varchar(300),
  rounds          integer NOT NULL DEFAULT 0,
  duration_ms     integer NOT NULL DEFAULT 0,
  from_cache      boolean NOT NULL DEFAULT false,
  had_error       boolean NOT NULL DEFAULT false,
  created_at      timestamptz NOT NULL DEFAULT now(),
  created_by      bigint,
  updated_at      timestamptz NOT NULL DEFAULT now(),
  updated_by      bigint,
  is_active       boolean NOT NULL DEFAULT true,
  is_deleted      boolean NOT NULL DEFAULT false,
  deleted_at      timestamptz,
  deleted_by      bigint,
  version         integer NOT NULL DEFAULT 1
);

CREATE INDEX IF NOT EXISTS ix_assistant_usage_user_created ON assistant_usage(user_id, created_at DESC);

-- Auditoría completa (sección 14 de database.sql).
SELECT ensure_audit_columns();
