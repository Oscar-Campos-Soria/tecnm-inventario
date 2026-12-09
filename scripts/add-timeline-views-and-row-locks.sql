-- ============================================================
-- VISTAS DE LÍNEA DE TIEMPO Y FUNCIONES DE BLOQUEO DE FILA
-- La API no ejecuta SQL directo: lee v_asset_timeline_refs / v_incident_timeline_refs y toma los
-- bloqueos con lock_asset_row / lock_software_license (mismas definiciones que database.sql §16).
-- Idempotente: seguro de re-ejecutar. Los despliegues existentes deben correrlo ANTES de la nueva API.
-- Uso: psql ... -v ON_ERROR_STOP=1 -f scripts/add-timeline-views-and-row-locks.sql
-- Requiere: database.sql.
-- ============================================================

SET search_path TO inventario, public;

-- Referencias de la bitácora a un activo (línea de tiempo del activo): sus propias filas, las que
-- mencionan su AssetId en el snapshot (PascalCase: lo serializa System.Text.Json) y las compras que lo incluyen.
CREATE OR REPLACE VIEW v_asset_timeline_refs AS
SELECT audit_log_id, record_id::text AS asset_key FROM audit_log WHERE table_name = 'assets'
UNION ALL SELECT audit_log_id, new_data ->> 'AssetId' FROM audit_log WHERE new_data ->> 'AssetId' IS NOT NULL
UNION ALL SELECT audit_log_id, old_data ->> 'AssetId' FROM audit_log WHERE old_data ->> 'AssetId' IS NOT NULL
UNION ALL SELECT l.audit_log_id, aa.asset_id::text FROM audit_log l
          JOIN acquisition_assets aa ON aa.acquisition_id = l.record_id WHERE l.table_name = 'acquisitions';

-- Referencias de la bitácora a un incidente (línea de tiempo del incidente).
CREATE OR REPLACE VIEW v_incident_timeline_refs AS
SELECT audit_log_id, record_id::text AS incident_key FROM audit_log WHERE table_name = 'incidents'
UNION ALL SELECT audit_log_id, new_data ->> 'IncidentId' FROM audit_log
          WHERE table_name <> 'incidents' AND new_data ->> 'IncidentId' IS NOT NULL;

-- Bloqueos de fila (SELECT ... FOR UPDATE) para que la API no use SQL directo.
-- Solo tienen efecto dentro de la transacción del llamador.
CREATE OR REPLACE FUNCTION lock_asset_row(p_asset_id bigint)
RETURNS TABLE (asset_id bigint, asset_status_id bigint, asset_status_code text, version integer)
LANGUAGE sql VOLATILE AS $$
  -- Subconsulta y no JOIN: tras esperar el lock, Postgres revalida la fila bloqueada y un JOIN contra el
  -- estado ANTERIOR (que otra transacción acaba de cambiar) la descartaría.
  SELECT a.asset_id, a.asset_status_id,
         (SELECT s.code::text FROM inventario.asset_statuses s WHERE s.asset_status_id = a.asset_status_id),
         a.version
  FROM inventario.assets a WHERE a.asset_id = p_asset_id FOR UPDATE $$;

CREATE OR REPLACE FUNCTION lock_software_license(p_license_id bigint)
RETURNS TABLE (license_id bigint) LANGUAGE sql VOLATILE AS $$
  SELECT l.license_id FROM inventario.software_licenses l WHERE l.license_id = p_license_id FOR UPDATE $$;
