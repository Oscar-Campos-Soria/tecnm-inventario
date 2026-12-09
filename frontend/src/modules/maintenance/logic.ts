// Lógica pura del módulo de mantenimiento: sin Vue ni http, para poder probarla
// con node --test (logic.spec.ts). Las reglas replican las del backend
// (backend/Features/Maintenance) solo como ayuda en pantalla: el servidor manda.
import type {
  CancelMaintenanceBody,
  CompleteMaintenanceBody,
  MaintenanceDetail,
  MaintenanceFilters,
  MaintenanceListItem,
  MaintenanceSchedule,
  MaintenanceStatus,
  RecordMaintenanceBody,
  ReleaseResult,
  ScheduleMaintenanceBody,
  StartDirectMaintenanceBody,
  StartMaintenanceBody,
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
  dateRange: 'La fecha final no puede ser anterior a la inicial.',
  performedRequired: 'La fecha de realización es obligatoria.',
  performedFuture: 'La fecha de realización no puede ser futura.',
  startedAfter: 'El inicio no puede ser posterior a la fecha de realización.',
  nextAfterPerformed: 'La fecha del próximo mantenimiento debe ser posterior a la de realización.',
  recordDescriptionRequired: 'Describe qué se hizo en el mantenimiento.',
  solutionRequired: 'Escribe la solución del incidente para resolverlo junto con el mantenimiento.',
  solutionLength: `La solución no puede superar ${LIMITS.textLength} caracteres.`,
  costComma: 'Usa punto para los decimales y sin separador de miles (por ejemplo 1234.50).',
  versionConflict: 'Otra persona modificó este mantenimiento mientras lo veías. Recarga para ver los datos actuales antes de intentarlo de nuevo.',
} as const

export const MAINTENANCE_STATUS_LABELS: Record<MaintenanceStatus, string> = {
  PROGRAMADO: 'Programado',
  EN_CURSO: 'En curso',
  COMPLETADO: 'Completado',
  CANCELADO: 'Cancelado',
}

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
  if (value.includes(',')) return { ok: false, error: MESSAGES.costComma }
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
  resolveIncident?: boolean
  incidentSolution?: string
}

/** POST /{id}/complete. `today` = "YYYY-MM-DD" local; la próxima fecha debe ser posterior. */
export function validateComplete(expectedVersion: number, form: CompleteForm, today: string): Result<CompleteMaintenanceBody> {
  if (form.description.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }
  if (form.partsUsed.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.partsLength }
  const cost = validateCost(form.cost)
  if (!cost.ok) return cost
  if (form.nextDate && form.nextDate <= today) return { ok: false, error: MESSAGES.nextFuture }
  const solution = form.incidentSolution?.trim() ?? ''
  if (form.resolveIncident && !solution) return { ok: false, error: MESSAGES.solutionRequired }
  if (form.resolveIncident && solution.length > LIMITS.textLength) return { ok: false, error: MESSAGES.solutionLength }
  return {
    ok: true,
    value: {
      expectedVersion,
      description: trimOrNull(form.description),
      partsUsed: trimOrNull(form.partsUsed),
      cost: cost.value,
      nextMaintenanceAt: form.nextDate ? dateInputToIso(form.nextDate) : null,
      ...(form.resolveIncident ? { resolveIncident: true as const, incidentSolution: solution } : {}),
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

// ---------- Página: pestaña y ventana del calendario en la URL ----------

export type MaintenanceTab = 'calendario' | 'lista'
export const SCHEDULE_WINDOWS = [30, 60, 90] as const
export type ScheduleWindow = (typeof SCHEDULE_WINDOWS)[number]

export interface PageView {
  tab: MaintenanceTab
  days: ScheduleWindow
}

export function readPageView(query: Record<string, QueryValue>): PageView {
  const tab = first(query.tab) === 'lista' ? 'lista' : 'calendario'
  const days = Number(first(query.days))
  return { tab, days: (SCHEDULE_WINDOWS as readonly number[]).includes(days) ? (days as ScheduleWindow) : 30 }
}

/** Query completa de la página para router.push: pestaña, ventana y filtros de la lista. */
export function pageQuery(view: PageView, filters: MaintenanceFilters): Record<string, string | string[]> {
  const query: Record<string, string | string[]> = { tab: view.tab, days: String(view.days) }
  const params = new URLSearchParams(filtersToQuery(filters).slice(1))
  for (const key of new Set(params.keys())) {
    query[key] = key === 'status' ? params.getAll(key) : params.get(key)!
  }
  return query
}

// ---------- Lista: filtros hacia la API ----------

const DATE_ONLY = /^\d{4}-\d{2}-\d{2}$/

/**
 * Desde/hasta son días locales en la URL; el backend compara instantes
 * (GetMaintenanceHandler: fecha de referencia >= from y <= to), así que se
 * envían como inicio y fin del día local en ISO UTC.
 */
export function toApiFilters(filters: MaintenanceFilters): MaintenanceFilters {
  const api: MaintenanceFilters = { ...filters }
  if (filters.from && DATE_ONLY.test(filters.from)) {
    const [y, m, d] = filters.from.split('-').map(Number)
    api.from = new Date(y, m - 1, d, 0, 0, 0, 0).toISOString()
  }
  if (filters.to && DATE_ONLY.test(filters.to)) {
    const [y, m, d] = filters.to.split('-').map(Number)
    api.to = new Date(y, m - 1, d, 23, 59, 59, 999).toISOString()
  }
  return api
}

export function dateRangeError(from: string | undefined, to: string | undefined): string | null {
  return from && to && to < from ? MESSAGES.dateRange : null
}

/** ¿Hay algún filtro aplicado? (la paginación no cuenta). */
export function hasActiveFilters(filters: MaintenanceFilters): boolean {
  return (
    filters.assetId !== undefined
    || (filters.status?.length ?? 0) > 0
    || filters.maintenanceTypeId !== undefined
    || filters.performedBy !== undefined
    || !!filters.from
    || !!filters.to
    || !!filters.search
    || filters.onlyOpen === true
  )
}

/** Fecha que ordena la lista (igual que el backend): realizado, iniciado o programado. */
export function referenceDate(item: Pick<MaintenanceListItem, 'performedAt' | 'startedAt' | 'scheduledAt'>): string | null {
  return item.performedAt ?? item.startedAt ?? item.scheduledAt
}

// ---------- Calendario ----------

export interface ScheduleRow {
  item: MaintenanceListItem
  // Fecha que vence: programada (vencidos y próximos) o próxima (preventivos sin programar).
  dueAt: string | null
}

export interface ScheduleSection {
  key: 'overdue' | 'upcoming' | 'dueWithoutSchedule'
  title: string
  emptyText: string
  count: number
  items: ScheduleRow[]
}

/**
 * Secciones del calendario. "Preventivos sin programar" trae el último preventivo
 * completado de cada activo: su fila enlaza a ese registro y vence en nextMaintenanceAt.
 */
export function scheduleSections(schedule: MaintenanceSchedule): ScheduleSection[] {
  return [
    {
      key: 'overdue',
      title: 'Vencidos',
      emptyText: 'Ningún mantenimiento programado está vencido.',
      count: schedule.counts.overdue,
      items: schedule.overdue.map((item) => ({ item, dueAt: item.scheduledAt })),
    },
    {
      key: 'upcoming',
      title: 'Próximos',
      emptyText: 'Nada programado en este periodo.',
      count: schedule.counts.upcoming,
      items: schedule.upcoming.map((item) => ({ item, dueAt: item.scheduledAt })),
    },
    {
      key: 'dueWithoutSchedule',
      title: 'Preventivos sin programar',
      emptyText: 'Ningún preventivo vence sin tener uno programado.',
      count: schedule.counts.dueWithoutSchedule,
      items: schedule.dueWithoutSchedule.map((item) => ({ item, dueAt: item.nextMaintenanceAt })),
    },
  ]
}

/** Días entre hoy ("YYYY-MM-DD" local) y la fecha, por día local (negativo = vencido). */
export function daysUntil(iso: string, today: string): number {
  const toUtcDay = (date: string) => {
    const [y, m, d] = date.split('-').map(Number)
    return Date.UTC(y, m - 1, d)
  }
  return Math.round((toUtcDay(isoToDateInput(iso)) - toUtcDay(today)) / 86_400_000)
}

export function dueLabel(iso: string | null, today: string): string {
  if (!iso) return 'Sin fecha'
  const days = daysUntil(iso, today)
  if (days < 0) return `Vencido hace ${-days} ${days === -1 ? 'día' : 'días'}`
  if (days === 0) return 'Vence hoy'
  return `En ${days} ${days === 1 ? 'día' : 'días'}`
}

// ---------- Commit C: acciones y modales ----------

export interface CatalogOption {
  id: number
  code: string
  name: string
}

/** Formulario de Editar con los valores guardados (el tipo se busca por código en el catálogo). */
export function editFormFrom(detail: MaintenanceDetail, types: readonly CatalogOption[]): EditForm {
  return {
    date: isoToDateInput(detail.scheduledAt),
    maintenanceTypeId: types.find((t) => t.code === detail.maintenanceTypeCode)?.id ?? null,
    performedBy: detail.performedBy?.id ?? null,
    description: detail.description ?? '',
  }
}

/**
 * Formulario de Completar: descripción y piezas precargadas. En el backend un
 * texto vacío CONSERVA lo guardado (CompleteMaintenanceHandler), no lo borra.
 */
export function completeFormFrom(detail: Pick<MaintenanceDetail, 'description' | 'partsUsed'>): CompleteForm {
  return { description: detail.description ?? '', partsUsed: detail.partsUsed ?? '', cost: '', nextDate: '' }
}

/**
 * Solo un correctivo cuyo incidente sigue abierto ofrece resolverlo al completar, y solo a
 * quien tiene incidents.resolve (rol o delegación): maintenance.manage no basta.
 */
export function canResolveIncident(
  detail: Pick<MaintenanceDetail, 'maintenanceTypeCode' | 'incident'>,
  hasPermission: (code: string) => boolean,
): boolean {
  return detail.maintenanceTypeCode === 'CORRECTIVO'
    && detail.incident !== null
    && OPEN_INCIDENT_STATUSES.includes(detail.incident.status)
    && hasPermission('incidents.resolve')
}

/** Aviso en Editar cuando el PUT va a borrar el técnico o la descripción (null explícito). */
export function clearedWarning(cleared: readonly ClearedField[]): string | null {
  const names = cleared.map((field) => (field === 'performedBy' ? 'el técnico asignado' : 'la descripción'))
  if (names.length === 0) return null
  return names.length === 1 ? `Se quitará ${names[0]}.` : `Se quitarán ${names.join(' y ')}.`
}

export interface StartDirectForm {
  assetId: number | null
  maintenanceTypeId: number | null
  performedBy: number | null
  description: string
  incidentId: number | null
}

/** POST /api/maintenance/start: queda EN_CURSO (técnico vacío = quien lo inicia, lo decide el backend). */
export function validateStartDirect(form: StartDirectForm): Result<StartDirectMaintenanceBody> {
  if (form.assetId === null) return { ok: false, error: MESSAGES.assetRequired }
  if (form.maintenanceTypeId === null) return { ok: false, error: MESSAGES.typeRequired }
  if (form.description.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }
  return {
    ok: true,
    value: {
      assetId: form.assetId,
      maintenanceTypeId: form.maintenanceTypeId,
      performedBy: form.performedBy,
      description: trimOrNull(form.description),
      incidentId: form.incidentId,
    },
  }
}

/** POST /{id}/start de un PROGRAMADO. */
export function buildStartBody(expectedVersion: number, incidentId: number | null): StartMaintenanceBody {
  return { expectedVersion, incidentId }
}

export interface IncidentOptionSource {
  incidentId: number
  title: string
  statusCode: string
  statusName: string
}

const OPEN_INCIDENT_STATUSES = ['ABIERTO', 'EN_DIAGNOSTICO', 'EN_REPARACION']

/** Incidentes que se pueden ligar: solo los abiertos (el backend rechaza los demás). */
export function openIncidentOptions(items: readonly IncidentOptionSource[]): { id: number; label: string }[] {
  return items
    .filter((i) => OPEN_INCIDENT_STATUSES.includes(i.statusCode))
    .map((i) => ({ id: i.incidentId, label: `#${i.incidentId} ${i.title} (${i.statusName})` }))
}

/** Aviso tras iniciar: el activo queda fuera de circulación. */
export function startMessage(assetStatusCode: string): string {
  return `Mantenimiento iniciado. El activo pasó a ${ASSET_STATUS_LABELS[assetStatusCode] ?? assetStatusCode}.`
}

/** Contador del motivo de cancelación (cuenta el texto recortado, como el backend). */
export function reasonCounter(reason: string): { count: number; over: boolean; label: string } {
  const count = reason.trim().length
  return { count, over: count > LIMITS.reasonLength, label: `${count}/${LIMITS.reasonLength}` }
}

/**
 * Clasifica el error de una acción. 409 de versión: mensaje propio y "Recargar"
 * (nunca se reintenta solo). 409 por documentos y el resto: el mensaje del servidor.
 */
export function actionError(status: number, message: string): { kind: 'version' | 'documents' | 'error'; message: string } {
  const kind = conflictKind(status, message)
  if (kind === 'version') return { kind, message: MESSAGES.versionConflict }
  return { kind: kind ?? 'error', message }
}

// ---------- Commit D: registro retroactivo (POST /api/maintenance/record) ----------

/**
 * Fecha de realización: si es HOY se envía el instante actual (mediodía local
 * podría quedar en el futuro y el backend lo rechaza); si es pasada, mediodía
 * local en ISO UTC (no cambia de día al pasar a UTC).
 */
export function performedAtToIso(date: string, today: string, now: Date = new Date()): string {
  return date === today ? now.toISOString() : dateInputToIso(date)
}

export interface RecordForm {
  assetId: number
  maintenanceTypeId: number | null
  date: string
  startDate: string
  description: string
  partsUsed: string
  cost: string
  nextDate: string
  performedBy: number | null
  incidentId: number | null
}

/**
 * Valida el registro con los mismos mensajes que RecordMaintenanceValidator.
 * Las fechas se comparan por día local. Inicio el mismo día que la realización
 * se omite (el backend usa la fecha de realización); un día anterior va a mediodía.
 */
export function validateRecord(form: RecordForm, today: string, now: Date = new Date()): Result<RecordMaintenanceBody> {
  if (form.maintenanceTypeId === null) return { ok: false, error: MESSAGES.typeRequired }
  if (!form.date) return { ok: false, error: MESSAGES.performedRequired }
  if (form.date > today) return { ok: false, error: MESSAGES.performedFuture }
  if (form.startDate && form.startDate > form.date) return { ok: false, error: MESSAGES.startedAfter }
  if (form.nextDate && form.nextDate <= form.date) return { ok: false, error: MESSAGES.nextAfterPerformed }
  const description = form.description.trim()
  if (description === '') return { ok: false, error: MESSAGES.recordDescriptionRequired }
  if (description.length > LIMITS.textLength) return { ok: false, error: MESSAGES.descriptionLength }
  if (form.partsUsed.trim().length > LIMITS.textLength) return { ok: false, error: MESSAGES.partsLength }
  const cost = validateCost(form.cost)
  if (!cost.ok) return cost
  return {
    ok: true,
    value: {
      assetId: form.assetId,
      maintenanceTypeId: form.maintenanceTypeId,
      performedAt: performedAtToIso(form.date, today, now),
      startedAt: form.startDate && form.startDate < form.date ? dateInputToIso(form.startDate) : null,
      description,
      partsUsed: trimOrNull(form.partsUsed),
      cost: cost.value,
      nextMaintenanceAt: form.nextDate ? dateInputToIso(form.nextDate) : null,
      performedBy: form.performedBy,
      incidentId: form.incidentId,
    },
  }
}

/** Registro retroactivo: se puede ligar un incidente del activo en cualquier estado. */
export function allIncidentOptions(items: readonly IncidentOptionSource[]): { id: number; label: string }[] {
  return items.map((i) => ({ id: i.incidentId, label: `#${i.incidentId} ${i.title} (${i.statusName})` }))
}

// ---------- Commit E: aviso al dar de baja el activo ----------

export const DISPOSAL_IN_PROGRESS_MESSAGE =
  'Este equipo tiene un mantenimiento en curso. Ciérralo o cancélalo antes de darlo de baja.'

/**
 * Aviso del modal de baja según los mantenimientos abiertos del activo. El
 * backend decide igual (CreateDisposalHandler): con un EN_CURSO rechaza la baja
 * y los PROGRAMADOS los cancela en la misma transacción.
 */
export function disposalMaintenanceNotice(items: readonly Pick<MaintenanceListItem, 'maintenanceRecordId' | 'status'>[]): {
  blocked: boolean
  inProgressId: number | null
  blockMessage: string | null
  scheduledCount: number
  scheduledMessage: string | null
} {
  const inProgress = items.find((i) => i.status === 'EN_CURSO') ?? null
  const scheduledCount = items.filter((i) => i.status === 'PROGRAMADO').length
  return {
    blocked: inProgress !== null,
    inProgressId: inProgress?.maintenanceRecordId ?? null,
    blockMessage: inProgress ? DISPOSAL_IN_PROGRESS_MESSAGE : null,
    scheduledCount,
    scheduledMessage: scheduledCount === 0
      ? null
      : scheduledCount === 1
        ? 'Se cancelará 1 mantenimiento programado.'
        : `Se cancelarán ${scheduledCount} mantenimientos programados.`,
  }
}
