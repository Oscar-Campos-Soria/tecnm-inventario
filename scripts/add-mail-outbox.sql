-- ============================================================
-- BANDEJA DE SALIDA DE CORREO (mail_outbox)
-- La API encola aquí los avisos de tickets (al cliente: el técnico espera su respuesta, ticket resuelto,
-- comentario nuevo; a la mesa de ayuda: ticket nuevo) y un proceso en segundo plano los manda por SMTP
-- con reintentos. Si el correo está apagado (Mail:Enabled=false) no se encola nada.
-- Idempotente: seguro de re-ejecutar.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-mail-outbox.sql
-- ============================================================

SET search_path TO inventario, public;

CREATE TABLE IF NOT EXISTS mail_outbox (
  mail_outbox_id  bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  to_address      varchar(254) NOT NULL,
  subject         varchar(200) NOT NULL,
  body            text NOT NULL,
  attempts        int NOT NULL DEFAULT 0,
  next_attempt_at timestamptz NOT NULL DEFAULT now(),
  sent_at         timestamptz,
  last_error      varchar(500),
  created_at      timestamptz NOT NULL DEFAULT now()
);
-- Lo que el proceso busca en cada pasada: pendientes cuyo turno ya llegó.
CREATE INDEX IF NOT EXISTS ix_mail_outbox_pending ON mail_outbox(next_attempt_at) WHERE sent_at IS NULL;
