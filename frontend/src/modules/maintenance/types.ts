// Tipos del módulo de mantenimiento: flujo M.1-M.5 del backend
// (backend/Features/Maintenance, specs/maintenance.spec.md).

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

// PROGRAMADO -> {EN_CURSO, CANCELADO}; EN_CURSO -> {COMPLETADO, CANCELADO}; COMPLETADO y CANCELADO son terminales.
export type MaintenanceStatus = 'PROGRAMADO' | 'EN_CURSO' | 'COMPLETADO' | 'CANCELADO'

export interface MaintenanceUserRef {
  id: number
  fullName: string
}

// Ítem del listado (GET /api/maintenance) y del calendario (GET /api/maintenance/schedule).
// Sin descripción, piezas ni costo: esos datos vienen solo en el detalle.
export interface MaintenanceListItem {
  maintenanceRecordId: number
  status: MaintenanceStatus
  assetId: number
  assetInventoryCode: string
  assetHostname: string | null
  assetIsDeleted: boolean
  maintenanceTypeCode: string
  maintenanceTypeName: string
  performedBy: MaintenanceUserRef | null
  scheduledAt: string | null
  startedAt: string | null
  performedAt: string | null
  nextMaintenanceAt: string | null
  incidentId: number | null
  version: number
}

export interface MaintenanceStatusRef {
  code: string
  name: string
}

export interface MaintenanceIncidentRef {
  id: number
  status: string
  title: string
}

// Detalle (GET /api/maintenance/{id}).
export interface MaintenanceDetail extends MaintenanceListItem {
  description: string | null
  partsUsed: string | null
  cost: number | null
  statusBefore: MaintenanceStatusRef | null
  statusAfter: MaintenanceStatusRef | null
  incident: MaintenanceIncidentRef | null
  cancelledAt: string | null
  cancellationReason: string | null
  createdAt: string
  createdBy: MaintenanceUserRef | null
}

export interface MaintenanceSchedule {
  generatedAt: string
  windowDays: number
  overdue: MaintenanceListItem[]
  upcoming: MaintenanceListItem[]
  dueWithoutSchedule: MaintenanceListItem[]
  counts: { overdue: number; upcoming: number; dueWithoutSchedule: number }
}

export interface MaintenanceTechnician {
  id: number
  fullName: string
}

// Filtros de GET /api/maintenance (status es repetible).
export interface MaintenanceFilters {
  pageNumber: number
  pageSize: number
  assetId?: number
  status?: MaintenanceStatus[]
  maintenanceTypeId?: number
  performedBy?: number
  from?: string
  to?: string
  search?: string
  onlyOpen?: boolean
}

// ---------- Cuerpos de escritura ----------

export interface ScheduleMaintenanceBody {
  assetId: number
  maintenanceTypeId: number
  scheduledAt: string
  performedBy: number | null
  description: string | null
}

export interface StartDirectMaintenanceBody {
  assetId: number
  maintenanceTypeId: number
  performedBy: number | null
  description: string | null
  incidentId: number | null
}

// POST /api/maintenance/record: un mantenimiento YA realizado (nace COMPLETADO).
export interface RecordMaintenanceBody {
  assetId: number
  maintenanceTypeId: number
  performedAt: string
  startedAt: string | null
  description: string
  partsUsed: string | null
  cost: number | null
  nextMaintenanceAt: string | null
  performedBy: number | null
  incidentId: number | null
}

export interface RecordMaintenanceResponse {
  maintenanceRecordId: number
  status: MaintenanceStatus
  assetId: number
  performedAt: string
  version: number
}

export interface StartMaintenanceBody {
  expectedVersion: number
  incidentId: number | null
}

export interface CompleteMaintenanceBody {
  expectedVersion: number
  description: string | null
  partsUsed: string | null
  cost: number | null
  nextMaintenanceAt: string | null
  // Correctivo ligado a un incidente abierto: lo resuelve en la misma operación.
  resolveIncident?: true
  incidentSolution?: string
}

export interface CancelMaintenanceBody {
  expectedVersion: number
  reason: string
}

// PUT /api/maintenance/{id}: estado COMPLETO de los editables. performedBy y
// description en null BORRAN el valor; scheduledAt y maintenanceTypeId solo
// van en PROGRAMADO (en EN_CURSO se omiten: omitidos = sin cambio).
export interface UpdateMaintenanceBody {
  expectedVersion: number
  scheduledAt?: string
  maintenanceTypeId?: number
  performedBy: number | null
  description: string | null
}

// ---------- Respuestas de escritura ----------

export interface ScheduleMaintenanceResponse {
  maintenanceRecordId: number
  status: MaintenanceStatus
  assetId: number
  assetStatusCode: string
  scheduledAt: string
  version: number
}

export interface StartMaintenanceResponse {
  maintenanceRecordId: number
  status: MaintenanceStatus
  assetId: number
  assetStatusCode: string
  startedAt: string
  version: number
}

// Completar y cancelar: dicen si el activo volvió a circular.
export interface ReleaseResult {
  maintenanceRecordId: number
  status: MaintenanceStatus
  assetId: number
  assetStatusCode: string
  released: boolean
  openIncidents: number
  version: number
}

export interface CompleteMaintenanceResponse extends ReleaseResult {
  performedAt: string
  resolvedIncidentId: number | null
}

export interface CancelMaintenanceResponse extends ReleaseResult {
  cancelledAt: string
}

export interface UpdateMaintenanceResponse {
  maintenanceRecordId: number
  status: MaintenanceStatus
  version: number
}

export interface DeleteMaintenanceResponse {
  maintenanceRecordId: number
  deleted: boolean
}
