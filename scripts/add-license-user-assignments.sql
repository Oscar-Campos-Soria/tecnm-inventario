-- Licencias asignadas a una persona (p. ej. Office 365 por cuenta) además de a un equipo.
-- software_license_assignments: asset_id pasa a opcional, nueva columna user_id y CHECK de que
-- cada asignación es exactamente de un equipo O de una persona. El conteo "en uso" suma ambas.
-- Idempotente: se puede ejecutar varias veces. database.sql ya trae el mismo resultado.
SET search_path TO inventario, public;

ALTER TABLE software_license_assignments
  ADD COLUMN IF NOT EXISTS user_id bigint;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'software_license_assignments_user_id_fkey') THEN
    ALTER TABLE software_license_assignments
      ADD CONSTRAINT software_license_assignments_user_id_fkey
      FOREIGN KEY (user_id) REFERENCES app_users(user_id);
  END IF;
END $$;

ALTER TABLE software_license_assignments
  ALTER COLUMN asset_id DROP NOT NULL;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_license_assignment_target') THEN
    ALTER TABLE software_license_assignments
      ADD CONSTRAINT ck_license_assignment_target CHECK (num_nonnulls(asset_id, user_id) = 1);
  END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_license_assignments_user
  ON software_license_assignments(user_id) WHERE user_id IS NOT NULL;
