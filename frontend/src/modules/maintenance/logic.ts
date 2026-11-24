// Lógica pura del módulo de mantenimiento: sin Vue ni http, para poder probarla
// con node --test (logic.test.ts). Las reglas replican las del backend
// (backend/Features/Maintenance) solo como ayuda en pantalla: el servidor manda.
import type {
  CancelMaintenanceBody,
  CompleteMaintenanceBody,
  MaintenanceDetail,
  MaintenanceFilters,
  MaintenanceListItem,
  MaintenanceStatus,
  ReleaseResult,
  ScheduleMaintenanceBody,
  UpdateMaintenanceBody,
} from './types.ts'

export const MAINTENANCE_STATUSES: readonly MaintenanceStatus[] = ['PROGRAMADO', 'EN_CURSO', 'COMPLETADO', 'CANCELADO']

// Límites del backend (validadores de Maintenance y PagedRequest).
export const LIMITS = {
  textLength: 4000,
  reasonLength: 500,
  searchLength: 200,
  maxPageSize: 100,
  defaultPageSize: 20,
  maxCost: 999_999_999_999.99,
} as const

// Textos en español; los que también da el backend son idénticos a los suyos.
export const MESSAGES = {
  costNumber: 'El costo debe ser un número.',
  costNegative: 'El costo no puede ser negativo.',
  costDecimals: 'El costo admite como máximo 2 decimales.',
  costMax: 'El costo excede el máximo permitido.',
  nextFuture: 'La fecha del próximo mantenimiento debe ser posterior a la actual.',
  descriptionLength: `La descripción no puede superar ${LIMITS.textLength} caracteres.`,
  partsLength: `Las piezas usadas no pueden superar ${LIMITS.textLength} caracteres.`,
  reasonRequired: 'El motivo de la cancelación es obligatorio.',
  reasonLength: `El motivo no puede superar ${LIMITS.reasonLength} caracteres.`,
  assetRequired: 'Elige el equipo.',
  typeRequired: 'Elige el tipo de mantenimiento.',
  dateRequired: 'La fecha programada es obligatoria.',
  pastDate: 'La fecha ya pasó, quedará como vencido.',
  notEditable: 'Un mantenimiento completado o cancelado no se puede editar.',
} as const

export type Result<T> = { ok: true; value: T } | { ok: false; error: string }

// ---------- Permisos y acciones ----------

export interface MaintenancePermissions {
  view: boolean
  manage: boolean
  delete: boolean
}

export function permissionsFrom(hasPermission: (code: string) => boolean): MaintenancePermissions {
  return {
    view: hasPermission('maintenance.view'),
    manage: hasPermission('maintenance.manage'),
    delete: hasPermission('maintenance.delete'),
  }
}

export interface MaintenanceActions {
  start: boolean
  complete: boolean
  cancel: boolean
  edit: boolean
  delete: boolean
}

/**
 * Acciones visibles según estado y permisos. Transiciones:
 * PROGRAMADO -> {EN_CURSO, CANCELADO}; EN_CURSO -> {COMPLETADO, CANCELADO}.
 * Borrar (maintenance.delete) nunca en EN_CURSO. Con el activo borrado
 * lógicamente solo queda borrar.
 */
export function maintenanceActions(
  item: Pick<MaintenanceListItem, 'status' | 'assetIsDeleted'>,
  perms: MaintenancePermissions,
): MaintenanceActions {
  const canDelete = perms.delete && item.status !== 'EN_CURSO'
  if (item.assetIsDeleted || !perms.manage) {
    return { start: false, complete: false, cancel: false, edit: false, delete: canDelete }
  }
  const scheduled = item.status === 'PROGRAMADO'
  const inProgress = item.status === 'EN_CURSO'
  return {
    start: scheduled,
    complete: inProgress,
    cancel: scheduled || inProgress,
    edit: scheduled || inProgress,
    delete: canDelete,
  }
}

// ---------- Fechas (solo fecha, a mediodía local; se envían en ISO UTC) ----------

/** "2026-11-08" (input type="date") -> mediodía local en ISO UTC: no cambia de día al pasar a UTC. */
export function dateInputToIso(date: string): string {
  const [y, m, d] = date.split('-').map(Number)
  return new Date(y, m - 1, d, 12).toISOString()
}

/** Fecha del servidor (ISO UTC) -> "YYYY-MM-DD" en hora local, para un input type="date". */
export function isoToDateInput(iso: string | null | undefined): string {
  if (!iso) return ''
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}

// ---------- Validaciones y cuerpos ----------

const trimOrNull = (text: string): string | null => (text.trim() === '' ? null : text.trim())

/** Costo: >= 0, máximo 2 decimales (los ceros a la derecha no cuentan) y tope del backend. */
export function validateCost(text: string): Result<number | null> {
  const value = text.trim()
  if (value === '') return { ok: true, value: null }
  if (/^-\d+(\.\d+)?$/.test(value)) return { ok: false, error: MESSAGES.costNegative }
  const match = /^\d+(?:\.(\d+))?$/.exec(value)
  if (!match) return { ok: false, error: MESSAGES.costNumber }
  if ((match[1] ?? '').replace(/0+$/, '').length > 2) return { ok: false, error: MESSAGES.costDecimals }
  const cost = Number(value)
  if (cost > LIMITS.maxCost) return { ok: false, error: MESSAGES.costMax }
  return { ok: true, value: cost }
}

export interface CompleteForm {
  description: string
  partsUsed: string
  cost: string
  nextDate: string
}

/** POST /{id}/complete. `today` = "YYYY-MM-DD" local; la próxima fecha debe ser posterior. */
export function validateComplete(expectedVersion: number, form: CompleteForm, today: string): Result<CompleteMaintenanceBody> {
  if (form.description.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }
  if (form.partsUsed.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.partsLength }
  const cost = validateCost(form.cost)
  if (!cost.ok) return cost
  if (form.nextDate && form.nextDate <= today) return { ok: false, error: MESSAGES.nextFuture }
  return {
    ok: true,
    value: {
      expectedVersion,
      description: trimOrNull(form.description),
      partsUsed: trimOrNull(form.partsUsed),
      cost: cost.value,
      nextMaintenanceAt: form.nextDate ? dateInputToIso(form.nextDate) : null,
    },
  }
}

/** POST /{id}/cancel: motivo obligatorio, máximo 500 (recortado, como el backend). */
export function validateCancel(expectedVersion: number, reason: string): Result<CancelMaintenanceBody> {
  const trimmed = reason.trim()
  if (trimmed === '') return { ok: false, error: MESSAGES.reasonRequired }
  if (trimmed.length > LIMITS.reasonLength) return { ok: false, error: MESSAGES.reasonLength }
  return { ok: true, value: { expectedVersion, reason: trimmed } }
}

export interface ScheduleForm {
  assetId: number | null
  maintenanceTypeId: number | null
  date: string
  performedBy: number | null
  description: string
}

/** POST /api/maintenance. Una fecha pasada no se bloquea (el backend la acepta): solo avisa. */
export function validateSchedule(
  form: ScheduleForm,
  today: string,
): { ok: true; value: ScheduleMaintenanceBody; warning: string | null } | { ok: false; error: string } {
  if (form.assetId === null) return { ok: false, error: MESSAGES.assetRequired }
  if (form.maintenanceTypeId === null) return { ok: false, error: MESSAGES.typeRequired }
  if (!form.date) return { ok: false, error: MESSAGES.dateRequired }
  if (form.description.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }
  return {
    ok: true,
    warning: form.date < today ? MESSAGES.pastDate : null,
    value: {
      assetId: form.assetId,
      maintenanceTypeId: form.maintenanceTypeId,
      scheduledAt: dateInputToIso(form.date),
      performedBy: form.performedBy,
      description: trimOrNull(form.description),
    },
  }
}

export interface EditForm {
  date: string
  maintenanceTypeId: number | null
  performedBy: number | null
  description: string
}

export type ClearedField = 'performedBy' | 'description'

/**
 * PUT /{id} con el estado COMPLETO de los editables. performedBy y description
 * van SIEMPRE (null los borra; `cleared` lista lo que se vacía, para el aviso).
 * PROGRAMADO: también scheduledAt (la guardada tal cual si el día no cambió) y
 * maintenanceTypeId. EN_CURSO: esos dos se omiten (omitidos = sin cambio,
 * UpdateMaintenanceHandler.cs:70 y :81).
 */
export function buildUpdateBody(
  detail: MaintenanceDetail,
  form: EditForm,
): { ok: true; value: UpdateMaintenanceBody; cleared: ClearedField[] } | { ok: false; error: string } {
  if (detail.status !== 'PROGRAMADO' && detail.status !== 'EN_CURSO') return { ok: false, error: MESSAGES.notEditable }
  if (form.description.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }

  const description = trimOrNull(form.description)
  const cleared: ClearedField[] = []
  if (detail.performedBy !== null && form.performedBy === null) cleared.push('performedBy')
  if (detail.description !== null && description === null) cleared.push('description')

  const value: UpdateMaintenanceBody = { expectedVersion: detail.version, performedBy: form.performedBy, description }
  if (detail.status === 'PROGRAMADO') {
    if (!form.date) return { ok: false, error: MESSAGES.dateRequired }
    if (form.maintenanceTypeId === null) return { ok: false, error: MESSAGES.typeRequired }
    // Mismo día que el guardado -> se reenvía la fecha tal cual (sin cambio falso).
    const stored = detail.scheduledAt
    const scheduledAt = stored !== null && isoToDateInput(stored) === form.date ? stored : dateInputToIso(form.date)
    return {
      ok: true,
      cleared,
      value: {
        expectedVersion: detail.version,
        scheduledAt,
        maintenanceTypeId: form.maintenanceTypeId,
        performedBy: form.performedBy,
        description,
      },
    }
  }
  return { ok: true, value, cleared }
}

// ---------- Filtros <-> URL ----------

const isStatus = (value: unknown): value is MaintenanceStatus =>
  typeof value === 'string' && (MAINTENANCE_STATUSES as readonly string[]).includes(value)

const clampPageSize = (size: number) => Math.min(Math.max(1, Math.trunc(size)), LIMITS.maxPageSize)

/** Filtros -> "?a=1&status=X&status=Y" para GET /api/maintenance (y para la URL de la pantalla). */
export function filtersToQuery(filters: MaintenanceFilters): string {
  const query = new URLSearchParams()
  query.set('pageNumber', String(Math.max(1, Math.trunc(filters.pageNumber))))
  query.set('pageSize', String(clampPageSize(filters.pageSize)))
  if (filters.assetId !== undefined) query.set('assetId', String(filters.assetId))
  for (const status of new Set(filters.status ?? [])) {
    if (isStatus(status)) query.append('status', status)
  }
  if (filters.maintenanceTypeId !== undefined) query.set('maintenanceTypeId', String(filters.maintenanceTypeId))
  if (filters.performedBy !== undefined) query.set('performedBy', String(filters.performedBy))
  if (filters.from) query.set('from', filters.from)
  if (filters.to) query.set('to', filters.to)
  const search = filters.search?.trim().slice(0, LIMITS.searchLength)
  if (search) query.set('search', search)
  if (filters.onlyOpen === true) query.set('onlyOpen', 'true')
  return `?${query}`
}

type QueryValue = string | null | undefined | (string | null)[]

const first = (value: QueryValue): string | undefined =>
  (Array.isArray(value) ? value[0] : value) ?? undefined

const positiveInt = (value: QueryValue): number | undefined => {
  const text = first(value)
  if (!text || !/^\d+$/.test(text)) return undefined
  const number = Number(text)
  return number > 0 ? number : undefined
}

/** URL (LocationQuery de vue-router) -> filtros válidos; lo inválido se descarta. */
export function queryToFilters(query: Record<string, QueryValue>): MaintenanceFilters {
  const filters: MaintenanceFilters = {
    pageNumber: positiveInt(query.pageNumber) ?? 1,
    pageSize: clampPageSize(positiveInt(query.pageSize) ?? LIMITS.defaultPageSize),
  }
  const assetId = positiveInt(query.assetId)
  if (assetId !== undefined) filters.assetId = assetId
  const rawStatus = query.status
  const status = [...new Set((Array.isArray(rawStatus) ? rawStatus : [rawStatus]).filter(isStatus))]
  if (status.length > 0) filters.status = status
  const typeId = positiveInt(query.maintenanceTypeId)
  if (typeId !== undefined) filters.maintenanceTypeId = typeId
  const performedBy = positiveInt(query.performedBy)
  if (performedBy !== undefined) filters.performedBy = performedBy
  const from = first(query.from)
  if (from) filters.from = from
  const to = first(query.to)
  if (to) filters.to = to
  const search = first(query.search)?.trim().slice(0, LIMITS.searchLength)
  if (search) filters.search = search
  if (first(query.onlyOpen) === 'true') filters.onlyOpen = true
  return filters
}

// ---------- Resultados y conflictos ----------

export const ASSET_STATUS_LABELS: Record<string, string> = {
  DISPONIBLE: 'Disponible',
  ASIGNADO: 'Asignado',
  EN_MANTENIMIENTO: 'En mantenimiento',
  CON_FALLA: 'Con falla',
  DADO_DE_BAJA: 'Dado de baja',
}

/** Aviso tras completar o cancelar: si el activo volvió a circular o por qué no. */
export function releaseMessage(result: Pick<ReleaseResult, 'released' | 'assetStatusCode' | 'openIncidents'>): string {
  const label = ASSET_STATUS_LABELS[result.assetStatusCode] ?? result.assetStatusCode
  if (result.released) return `El activo volvió a circular: ${label}.`
  const incidents = result.openIncidents > 0
    ? ` Tiene ${result.openIncidents} ${result.openIncidents === 1 ? 'incidente abierto' : 'incidentes abiertos'}.`
    : ''
  return `El activo sigue fuera de circulación: ${label}.${incidents}`
}

const DOCUMENTS_CONFLICT = 'El mantenimiento tiene documentos asociados.'

/**
 * 409 de versión -> mostrar el mensaje con "Recargar" (nunca reintentar solo).
 * 409 por documentos -> mostrar tal cual, sin "Recargar".
 */
export function conflictKind(status: number, message: string): 'version' | 'documents' | null {
  if (status !== 409) return null
  return message === DOCUMENTS_CONFLICT ? 'documents' : 'version'
}
