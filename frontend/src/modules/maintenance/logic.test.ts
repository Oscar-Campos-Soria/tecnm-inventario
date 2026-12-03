// Tests de la lógica pura del módulo (node --test, sin paquetes: Node ejecuta el
// TypeScript directamente). Ejecutar desde frontend/: npm test
import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import {
  MESSAGES,
  buildUpdateBody,
  actionError,
  canResolveIncident,
  disposalMaintenanceNotice,
  allIncidentOptions,
  performedAtToIso,
  validateRecord,
  buildStartBody,
  clearedWarning,
  completeFormFrom,
  conflictKind,
  dateInputToIso,
  editFormFrom,
  openIncidentOptions,
  reasonCounter,
  startMessage,
  validateStartDirect,
  dateRangeError,
  daysUntil,
  dueLabel,
  hasActiveFilters,
  pageQuery,
  readPageView,
  referenceDate,
  scheduleSections,
  toApiFilters,
  filtersToQuery,
  isoToDateInput,
  maintenanceActions,
  permissionsFrom,
  queryToFilters,
  releaseMessage,
  validateCancel,
  validateComplete,
  validateCost,
  validateSchedule,
} from './logic.ts'
import type { MaintenanceDetail, MaintenanceListItem, MaintenanceSchedule, MaintenanceStatus } from './types.ts'

const ALL = { view: true, manage: true, delete: true }
const VIEW_ONLY = { view: true, manage: false, delete: false }
const MANAGE = { view: true, manage: true, delete: false }

function detail(overrides: Partial<MaintenanceDetail> = {}): MaintenanceDetail {
  return {
    maintenanceRecordId: 7,
    status: 'PROGRAMADO',
    assetId: 3,
    assetInventoryCode: 'TEC-0003',
    assetHostname: null,
    assetIsDeleted: false,
    maintenanceTypeCode: 'PREVENTIVO',
    maintenanceTypeName: 'Preventivo',
    performedBy: { id: 2, fullName: 'Técnico Prueba' },
    scheduledAt: '2026-12-01T18:00:00.123456Z',
    startedAt: null,
    performedAt: null,
    nextMaintenanceAt: null,
    incidentId: null,
    version: 4,
    description: 'Limpieza interna',
    partsUsed: null,
    cost: null,
    statusBefore: null,
    statusAfter: null,
    incident: null,
    cancelledAt: null,
    cancellationReason: null,
    createdAt: '2026-11-01T10:00:00Z',
    createdBy: null,
    ...overrides,
  }
}

describe('maintenanceActions: acciones por estado y permiso', () => {
  const none = { start: false, complete: false, cancel: false, edit: false, delete: false }

  test('PROGRAMADO con manage: iniciar, cancelar y editar; nunca completar', () => {
    assert.deepEqual(maintenanceActions({ status: 'PROGRAMADO', assetIsDeleted: false }, MANAGE),
      { ...none, start: true, cancel: true, edit: true })
  })

  test('EN_CURSO con manage: completar, cancelar y editar; nunca iniciar', () => {
    assert.deepEqual(maintenanceActions({ status: 'EN_CURSO', assetIsDeleted: false }, MANAGE),
      { ...none, complete: true, cancel: true, edit: true })
  })

  test('COMPLETADO y CANCELADO son terminales: sin acciones de manage', () => {
    for (const status of ['COMPLETADO', 'CANCELADO'] as MaintenanceStatus[]) {
      assert.deepEqual(maintenanceActions({ status, assetIsDeleted: false }, MANAGE), none)
    }
  })

  test('borrar exige maintenance.delete y nunca en EN_CURSO (el backend responde 400)', () => {
    assert.equal(maintenanceActions({ status: 'PROGRAMADO', assetIsDeleted: false }, ALL).delete, true)
    assert.equal(maintenanceActions({ status: 'COMPLETADO', assetIsDeleted: false }, ALL).delete, true)
    assert.equal(maintenanceActions({ status: 'EN_CURSO', assetIsDeleted: false }, ALL).delete, false)
    assert.equal(maintenanceActions({ status: 'PROGRAMADO', assetIsDeleted: false }, MANAGE).delete, false)
  })

  test('solo view: ninguna acción', () => {
    for (const status of ['PROGRAMADO', 'EN_CURSO', 'COMPLETADO', 'CANCELADO'] as MaintenanceStatus[]) {
      assert.deepEqual(maintenanceActions({ status, assetIsDeleted: false }, VIEW_ONLY), none)
    }
  })

  test('activo borrado lógicamente: solo borrar (si hay permiso y no está EN_CURSO)', () => {
    assert.deepEqual(maintenanceActions({ status: 'PROGRAMADO', assetIsDeleted: true }, ALL), { ...none, delete: true })
    assert.deepEqual(maintenanceActions({ status: 'EN_CURSO', assetIsDeleted: true }, ALL), none)
  })

  test('permissionsFrom traduce hasPermission a view/manage/delete', () => {
    const granted = new Set(['maintenance.view', 'maintenance.delete'])
    assert.deepEqual(permissionsFrom((code) => granted.has(code)), { view: true, manage: false, delete: true })
  })
})

describe('fechas: solo fecha, a mediodía local, enviadas en ISO UTC', () => {
  test('dateInputToIso usa mediodía local y vuelve al mismo día', () => {
    const iso = dateInputToIso('2026-11-08')
    assert.match(iso, /Z$/)
    assert.equal(new Date(iso).getHours(), 12)
    assert.equal(isoToDateInput(iso), '2026-11-08')
  })

  test('isoToDateInput muestra el día local de una fecha del servidor', () => {
    const local = new Date(2026, 0, 31, 23, 30)
    assert.equal(isoToDateInput(local.toISOString()), '2026-01-31')
    assert.equal(isoToDateInput(null), '')
  })
})

describe('validateCost: mismas reglas que el backend', () => {
  test('vacío = sin costo', () => assert.deepEqual(validateCost('  '), { ok: true, value: null }))
  test('entero y dos decimales', () => {
    assert.deepEqual(validateCost('850'), { ok: true, value: 850 })
    assert.deepEqual(validateCost('850.5'), { ok: true, value: 850.5 })
    assert.deepEqual(validateCost('0.99'), { ok: true, value: 0.99 })
  })
  test('ceros a la derecha no cuentan como decimales (ignoreTrailingZeros)', () => {
    assert.deepEqual(validateCost('1.500'), { ok: true, value: 1.5 })
  })
  test('tres decimales se rechazan', () => {
    assert.deepEqual(validateCost('1.255'), { ok: false, error: MESSAGES.costDecimals })
  })
  test('negativo, texto y exceso se rechazan', () => {
    assert.deepEqual(validateCost('-1'), { ok: false, error: MESSAGES.costNegative })
    assert.deepEqual(validateCost('abc'), { ok: false, error: MESSAGES.costNumber })
    assert.deepEqual(validateCost('1000000000000'), { ok: false, error: MESSAGES.costMax })
  })
})

describe('validateComplete', () => {
  const today = '2026-11-10'
  const empty = { description: '', partsUsed: '', cost: '', nextDate: '' }

  test('arma el cuerpo con la versión vista y null en lo vacío', () => {
    assert.deepEqual(validateComplete(4, empty, today), {
      ok: true,
      value: { expectedVersion: 4, description: null, partsUsed: null, cost: null, nextMaintenanceAt: null },
    })
  })

  test('recorta textos, convierte costo y próxima fecha', () => {
    const result = validateComplete(4, { description: ' Se limpió ', partsUsed: ' Pasta ', cost: '120.50', nextDate: '2027-05-10' }, today)
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.equal(result.value.description, 'Se limpió')
    assert.equal(result.value.partsUsed, 'Pasta')
    assert.equal(result.value.cost, 120.5)
    assert.equal(result.value.nextMaintenanceAt, dateInputToIso('2027-05-10'))
  })

  test('costo con 3 decimales se rechaza', () => {
    assert.deepEqual(validateComplete(4, { ...empty, cost: '10.123' }, today), { ok: false, error: MESSAGES.costDecimals })
  })

  test('próxima fecha debe ser posterior a hoy', () => {
    assert.deepEqual(validateComplete(4, { ...empty, nextDate: today }, today), { ok: false, error: MESSAGES.nextFuture })
    assert.deepEqual(validateComplete(4, { ...empty, nextDate: '2026-11-01' }, today), { ok: false, error: MESSAGES.nextFuture })
  })

  test('resolver el incidente exige solución y la envía recortada', () => {
    assert.deepEqual(validateComplete(4, { ...empty, resolveIncident: true, incidentSolution: '  ' }, today), { ok: false, error: MESSAGES.solutionRequired })
    assert.deepEqual(validateComplete(4, { ...empty, resolveIncident: true, incidentSolution: 'x'.repeat(4001) }, today), { ok: false, error: MESSAGES.solutionLength })
    const result = validateComplete(4, { ...empty, resolveIncident: true, incidentSolution: ' Cambio de fuente ' }, today)
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.equal(result.value.resolveIncident, true)
    assert.equal(result.value.incidentSolution, 'Cambio de fuente')
  })

  test('sin la casilla no se envían los campos del incidente aunque haya texto', () => {
    const result = validateComplete(4, { ...empty, resolveIncident: false, incidentSolution: 'algo' }, today)
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.equal('resolveIncident' in result.value, false)
    assert.equal('incidentSolution' in result.value, false)
  })

  test('textos de más de 4000 caracteres se rechazan', () => {
    assert.deepEqual(validateComplete(4, { ...empty, description: 'x'.repeat(4001) }, today), { ok: false, error: MESSAGES.descriptionLength })
    assert.deepEqual(validateComplete(4, { ...empty, partsUsed: 'x'.repeat(4001) }, today), { ok: false, error: MESSAGES.partsLength })
  })
})

describe('validateCancel', () => {
  test('motivo obligatorio', () => {
    assert.deepEqual(validateCancel(3, '   '), { ok: false, error: MESSAGES.reasonRequired })
  })
  test('máximo 500 caracteres (recortado)', () => {
    assert.deepEqual(validateCancel(3, 'x'.repeat(501)), { ok: false, error: MESSAGES.reasonLength })
    assert.equal(validateCancel(3, ` ${'x'.repeat(500)} `).ok, true)
  })
  test('cuerpo con la versión vista y el motivo recortado', () => {
    assert.deepEqual(validateCancel(3, ' Equipo prestado '), { ok: true, value: { expectedVersion: 3, reason: 'Equipo prestado' } })
  })
})

describe('validateSchedule', () => {
  const today = '2026-11-10'
  const form = { assetId: 3, maintenanceTypeId: 1, date: '2026-12-01', performedBy: null, description: ' Limpieza ' }

  test('cuerpo completo, sin aviso con fecha futura', () => {
    assert.deepEqual(validateSchedule(form, today), {
      ok: true,
      warning: null,
      value: { assetId: 3, maintenanceTypeId: 1, scheduledAt: dateInputToIso('2026-12-01'), performedBy: null, description: 'Limpieza' },
    })
  })

  test('fecha pasada: no bloquea, avisa que quedará vencido', () => {
    const result = validateSchedule({ ...form, date: '2026-11-01' }, today)
    assert.equal(result.ok, true)
    if (result.ok) assert.equal(result.warning, MESSAGES.pastDate)
  })

  test('equipo, tipo y fecha obligatorios', () => {
    assert.deepEqual(validateSchedule({ ...form, assetId: null }, today), { ok: false, error: MESSAGES.assetRequired })
    assert.deepEqual(validateSchedule({ ...form, maintenanceTypeId: null }, today), { ok: false, error: MESSAGES.typeRequired })
    assert.deepEqual(validateSchedule({ ...form, date: '' }, today), { ok: false, error: MESSAGES.dateRequired })
  })
})

describe('buildUpdateBody: PUT con el estado completo de los editables', () => {
  test('PROGRAMADO sin tocar la fecha reenvía la guardada tal cual', () => {
    const d = detail()
    const result = buildUpdateBody(d, { date: isoToDateInput(d.scheduledAt), maintenanceTypeId: 1, performedBy: 2, description: 'Limpieza interna' })
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.equal(result.value.scheduledAt, '2026-12-01T18:00:00.123456Z')
  })

  test('PROGRAMADO con fecha nueva la envía a mediodía local', () => {
    const result = buildUpdateBody(detail(), { date: '2026-12-15', maintenanceTypeId: 1, performedBy: 2, description: 'x' })
    assert.equal(result.ok, true)
    if (result.ok) assert.equal(result.value.scheduledAt, dateInputToIso('2026-12-15'))
  })

  test('description y performedBy van SIEMPRE, aunque no cambien', () => {
    const d = detail()
    const result = buildUpdateBody(d, { date: isoToDateInput(d.scheduledAt), maintenanceTypeId: 1, performedBy: 2, description: 'Limpieza interna' })
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.ok(Object.hasOwn(result.value, 'description'))
    assert.ok(Object.hasOwn(result.value, 'performedBy'))
    assert.deepEqual(result.value, {
      expectedVersion: 4,
      scheduledAt: '2026-12-01T18:00:00.123456Z',
      maintenanceTypeId: 1,
      performedBy: 2,
      description: 'Limpieza interna',
    })
    assert.deepEqual(result.cleared, [])
  })

  test('vaciar técnico o descripción manda null explícito y lo reporta para el aviso', () => {
    const d = detail()
    const result = buildUpdateBody(d, { date: isoToDateInput(d.scheduledAt), maintenanceTypeId: 1, performedBy: null, description: '   ' })
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.equal(result.value.performedBy, null)
    assert.equal(result.value.description, null)
    assert.deepEqual(result.cleared, ['performedBy', 'description'])
  })

  test('EN_CURSO omite scheduledAt y maintenanceTypeId (omitidos = sin cambio)', () => {
    const d = detail({ status: 'EN_CURSO', startedAt: '2026-11-09T10:00:00Z' })
    const result = buildUpdateBody(d, { date: '2027-01-01', maintenanceTypeId: 99, performedBy: 2, description: 'Cambio de disco' })
    assert.equal(result.ok, true)
    if (!result.ok) return
    assert.deepEqual(result.value, { expectedVersion: 4, performedBy: 2, description: 'Cambio de disco' })
    assert.equal(Object.hasOwn(result.value, 'scheduledAt'), false)
    assert.equal(Object.hasOwn(result.value, 'maintenanceTypeId'), false)
  })

  test('PROGRAMADO exige fecha y tipo', () => {
    assert.deepEqual(buildUpdateBody(detail(), { date: '', maintenanceTypeId: 1, performedBy: 2, description: '' }), { ok: false, error: MESSAGES.dateRequired })
    assert.deepEqual(buildUpdateBody(detail(), { date: '2026-12-01', maintenanceTypeId: null, performedBy: 2, description: '' }), { ok: false, error: MESSAGES.typeRequired })
  })

  test('COMPLETADO y CANCELADO no se editan', () => {
    for (const status of ['COMPLETADO', 'CANCELADO'] as MaintenanceStatus[]) {
      assert.deepEqual(buildUpdateBody(detail({ status }), { date: '', maintenanceTypeId: null, performedBy: null, description: '' }), { ok: false, error: MESSAGES.notEditable })
    }
  })
})

describe('filtros en la URL', () => {
  test('status repetible, sin duplicados ni valores inválidos; vacíos fuera', () => {
    const query = filtersToQuery({ pageNumber: 2, pageSize: 20, status: ['EN_CURSO', 'PROGRAMADO', 'EN_CURSO'], search: '  ', onlyOpen: false })
    assert.equal(query, '?pageNumber=2&pageSize=20&status=EN_CURSO&status=PROGRAMADO')
  })

  test('pageSize con tope 100 y search recortado a 200', () => {
    const query = new URLSearchParams(filtersToQuery({ pageNumber: 1, pageSize: 500, search: ` ${'a'.repeat(250)} ` }).slice(1))
    assert.equal(query.get('pageSize'), '100')
    assert.equal(query.get('search')?.length, 200)
  })

  test('todos los filtros', () => {
    const query = filtersToQuery({ pageNumber: 1, pageSize: 10, assetId: 3, maintenanceTypeId: 2, performedBy: 5, from: '2026-01-01', to: '2026-12-31', search: 'disco', onlyOpen: true })
    assert.equal(query, '?pageNumber=1&pageSize=10&assetId=3&maintenanceTypeId=2&performedBy=5&from=2026-01-01&to=2026-12-31&search=disco&onlyOpen=true')
  })

  test('queryToFilters lee la URL y descarta lo inválido', () => {
    assert.deepEqual(
      queryToFilters({ pageNumber: '3', pageSize: '999', status: ['EN_CURSO', 'X', null], assetId: 'abc', maintenanceTypeId: '2', onlyOpen: 'true', search: ' disco ' }),
      { pageNumber: 3, pageSize: 100, status: ['EN_CURSO'], maintenanceTypeId: 2, onlyOpen: true, search: 'disco' },
    )
    assert.deepEqual(queryToFilters({}), { pageNumber: 1, pageSize: 20 })
  })

  test('ida y vuelta conserva los filtros', () => {
    const filters = { pageNumber: 2, pageSize: 50, status: ['PROGRAMADO' as const], performedBy: 4, onlyOpen: true }
    const params = new URLSearchParams(filtersToQuery(filters).slice(1))
    const record: Record<string, string | string[]> = {}
    for (const key of new Set(params.keys())) {
      const all = params.getAll(key)
      record[key] = all.length > 1 || key === 'status' ? all : all[0]
    }
    assert.deepEqual(queryToFilters(record), filters)
  })
})

describe('mensajes de resultado y conflictos', () => {
  test('releaseMessage dice si el activo se liberó', () => {
    assert.equal(releaseMessage({ released: true, assetStatusCode: 'DISPONIBLE', openIncidents: 0 }), 'El activo volvió a circular: Disponible.')
    assert.equal(
      releaseMessage({ released: false, assetStatusCode: 'CON_FALLA', openIncidents: 2 }),
      'El activo sigue fuera de circulación: Con falla. Tiene 2 incidentes abiertos.',
    )
  })

  test('conflictKind distingue versión de documentos', () => {
    assert.equal(conflictKind(409, 'El mantenimiento fue modificado por otro usuario mientras tanto.'), 'version')
    assert.equal(conflictKind(409, 'El mantenimiento tiene documentos asociados.'), 'documents')
    assert.equal(conflictKind(400, 'Otro error'), null)
  })
})

// ---------- Commit B: listado, calendario y URL ----------

function listItem(overrides: Partial<MaintenanceListItem> = {}): MaintenanceListItem {
  return {
    maintenanceRecordId: 7,
    status: 'PROGRAMADO',
    assetId: 3,
    assetInventoryCode: 'TEC-0003',
    assetHostname: null,
    assetIsDeleted: false,
    maintenanceTypeCode: 'PREVENTIVO',
    maintenanceTypeName: 'Preventivo',
    performedBy: null,
    scheduledAt: '2026-12-01T18:00:00Z',
    startedAt: null,
    performedAt: null,
    nextMaintenanceAt: null,
    incidentId: null,
    version: 1,
    ...overrides,
  }
}

describe('vista de la página en la URL (pestaña y ventana)', () => {
  test('por omisión: calendario a 30 días', () => {
    assert.deepEqual(readPageView({}), { tab: 'calendario', days: 30 })
  })
  test('lee pestaña y ventana válidas; descarta lo demás', () => {
    assert.deepEqual(readPageView({ tab: 'lista', days: '90' }), { tab: 'lista', days: 90 })
    assert.deepEqual(readPageView({ tab: 'otra', days: '45' }), { tab: 'calendario', days: 30 })
  })
  test('pageQuery junta pestaña, ventana y filtros (status como arreglo)', () => {
    assert.deepEqual(
      pageQuery({ tab: 'lista', days: 60 }, { pageNumber: 2, pageSize: 20, status: ['EN_CURSO', 'PROGRAMADO'], search: 'disco' }),
      { tab: 'lista', days: '60', pageNumber: '2', pageSize: '20', status: ['EN_CURSO', 'PROGRAMADO'], search: 'disco' },
    )
  })
  test('pageQuery -> URL -> readPageView/queryToFilters vuelve a lo mismo', () => {
    const view = { tab: 'lista' as const, days: 90 as const }
    const filters = { pageNumber: 3, pageSize: 20, status: ['CANCELADO' as const], maintenanceTypeId: 2, from: '2026-01-01', onlyOpen: true }
    const query = pageQuery(view, filters)
    assert.deepEqual(readPageView(query), view)
    assert.deepEqual(queryToFilters(query), filters)
  })
})

describe('filtros de la lista', () => {
  test('desde/hasta (días locales) se envían como inicio y fin del día local en ISO', () => {
    const api = toApiFilters({ pageNumber: 1, pageSize: 20, from: '2026-11-01', to: '2026-11-30', search: 'x' })
    assert.equal(api.from, new Date(2026, 10, 1, 0, 0, 0, 0).toISOString())
    assert.equal(api.to, new Date(2026, 10, 30, 23, 59, 59, 999).toISOString())
    assert.equal(api.search, 'x')
  })
  test('rango invertido se rechaza; rango parcial o vacío se acepta', () => {
    assert.equal(dateRangeError('2026-11-30', '2026-11-01'), MESSAGES.dateRange)
    assert.equal(dateRangeError('2026-11-01', '2026-11-01'), null)
    assert.equal(dateRangeError('2026-11-01', undefined), null)
    assert.equal(dateRangeError(undefined, undefined), null)
  })
  test('hasActiveFilters ignora la paginación', () => {
    assert.equal(hasActiveFilters({ pageNumber: 4, pageSize: 50 }), false)
    assert.equal(hasActiveFilters({ pageNumber: 1, pageSize: 20, onlyOpen: true }), true)
    assert.equal(hasActiveFilters({ pageNumber: 1, pageSize: 20, status: [] }), false)
  })
  test('referenceDate: realizado, si no iniciado, si no programado (como ordena el backend)', () => {
    assert.equal(referenceDate(listItem({ performedAt: 'P', startedAt: 'S', scheduledAt: 'C' })), 'P')
    assert.equal(referenceDate(listItem({ performedAt: null, startedAt: 'S', scheduledAt: 'C' })), 'S')
    assert.equal(referenceDate(listItem({ performedAt: null, startedAt: null, scheduledAt: 'C' })), 'C')
    assert.equal(referenceDate(listItem({ performedAt: null, startedAt: null, scheduledAt: null })), null)
  })
})

describe('calendario', () => {
  const schedule: MaintenanceSchedule = {
    generatedAt: '2026-11-10T12:00:00Z',
    windowDays: 30,
    overdue: [listItem({ maintenanceRecordId: 1, scheduledAt: '2026-11-01T18:00:00Z' })],
    upcoming: [listItem({ maintenanceRecordId: 2, scheduledAt: '2026-11-20T18:00:00Z' }), listItem({ maintenanceRecordId: 3 })],
    dueWithoutSchedule: [listItem({ maintenanceRecordId: 4, status: 'COMPLETADO', scheduledAt: null, nextMaintenanceAt: '2026-11-25T18:00:00Z' })],
    counts: { overdue: 1, upcoming: 2, dueWithoutSchedule: 1 },
  }

  test('tres secciones en orden, con los contadores del servidor', () => {
    const sections = scheduleSections(schedule)
    assert.deepEqual(sections.map((s) => [s.key, s.count, s.items.length]), [
      ['overdue', 1, 1], ['upcoming', 2, 2], ['dueWithoutSchedule', 1, 1],
    ])
    assert.deepEqual(sections.map((s) => s.title), ['Vencidos', 'Próximos', 'Preventivos sin programar'])
  })

  test('fecha que cuenta: programada en vencidos/próximos; próxima en sin programar', () => {
    const [overdue, upcoming, due] = scheduleSections(schedule)
    assert.equal(overdue.items[0].dueAt, '2026-11-01T18:00:00Z')
    assert.equal(upcoming.items[0].dueAt, '2026-11-20T18:00:00Z')
    assert.equal(due.items[0].dueAt, '2026-11-25T18:00:00Z')
    // "Sin programar" enlaza al último preventivo completado: su propio registro.
    assert.equal(due.items[0].item.maintenanceRecordId, 4)
  })

  test('daysUntil y dueLabel cuentan por día local', () => {
    const at = (d: number) => new Date(2026, 10, d, 9, 0).toISOString()
    assert.equal(daysUntil(at(8), '2026-11-10'), -2)
    assert.equal(daysUntil(at(10), '2026-11-10'), 0)
    assert.equal(daysUntil(at(11), '2026-11-10'), 1)
    assert.equal(dueLabel(at(8), '2026-11-10'), 'Vencido hace 2 días')
    assert.equal(dueLabel(at(9), '2026-11-10'), 'Vencido hace 1 día')
    assert.equal(dueLabel(at(10), '2026-11-10'), 'Vence hoy')
    assert.equal(dueLabel(at(11), '2026-11-10'), 'En 1 día')
    assert.equal(dueLabel(at(15), '2026-11-10'), 'En 5 días')
    assert.equal(dueLabel(null, '2026-11-10'), 'Sin fecha')
  })
})

// ---------- Commit C: acciones y modales ----------

describe('costo escrito con coma', () => {
  test('validateCost explica que se usa punto', () => {
    assert.deepEqual(validateCost('850,50'), { ok: false, error: MESSAGES.costComma })
    assert.deepEqual(validateCost('1,234.50'), { ok: false, error: MESSAGES.costComma })
  })
  test('validateComplete propaga el mensaje de la coma', () => {
    assert.deepEqual(
      validateComplete(4, { description: '', partsUsed: '', cost: '10,5', nextDate: '' }, '2026-11-10'),
      { ok: false, error: MESSAGES.costComma },
    )
  })
})

describe('formularios iniciales desde el detalle', () => {
  const types = [{ id: 1, code: 'PREVENTIVO', name: 'Preventivo' }, { id: 2, code: 'CORRECTIVO', name: 'Correctivo' }]

  test('editFormFrom: fecha local, id del tipo por código, técnico y descripción', () => {
    const d = detail()
    assert.deepEqual(editFormFrom(d, types), {
      date: isoToDateInput(d.scheduledAt),
      maintenanceTypeId: 1,
      performedBy: 2,
      description: 'Limpieza interna',
    })
  })
  test('editFormFrom sin tipo conocido ni técnico', () => {
    const d = detail({ maintenanceTypeCode: 'OTRO', performedBy: null, description: null })
    assert.deepEqual(editFormFrom(d, types), { date: isoToDateInput(d.scheduledAt), maintenanceTypeId: null, performedBy: null, description: '' })
  })
  test('el formulario de edición sin cambios produce el PUT sin cambio falso', () => {
    const d = detail()
    const result = buildUpdateBody(d, editFormFrom(d, types))
    assert.equal(result.ok, true)
    if (result.ok) assert.equal(result.value.scheduledAt, d.scheduledAt)
  })
  test('completeFormFrom precarga descripción y piezas (vacías conservan lo guardado en el backend)', () => {
    assert.deepEqual(completeFormFrom(detail({ partsUsed: 'Pasta' })), { description: 'Limpieza interna', partsUsed: 'Pasta', cost: '', nextDate: '' })
    assert.deepEqual(completeFormFrom(detail({ description: null })), { description: '', partsUsed: '', cost: '', nextDate: '' })
  })
})

describe('aviso al vaciar en Editar', () => {
  test('nombra lo que se quitará', () => {
    assert.equal(clearedWarning([]), null)
    assert.equal(clearedWarning(['performedBy']), 'Se quitará el técnico asignado.')
    assert.equal(clearedWarning(['description']), 'Se quitará la descripción.')
    assert.equal(clearedWarning(['performedBy', 'description']), 'Se quitarán el técnico asignado y la descripción.')
  })
})

describe('iniciar', () => {
  const form = { assetId: 3, maintenanceTypeId: 2, performedBy: null, description: ' Falla de disco ', incidentId: 9 }

  test('validateStartDirect arma el cuerpo', () => {
    assert.deepEqual(validateStartDirect(form), {
      ok: true,
      value: { assetId: 3, maintenanceTypeId: 2, performedBy: null, description: 'Falla de disco', incidentId: 9 },
    })
  })
  test('validateStartDirect exige equipo y tipo', () => {
    assert.deepEqual(validateStartDirect({ ...form, assetId: null }), { ok: false, error: MESSAGES.assetRequired })
    assert.deepEqual(validateStartDirect({ ...form, maintenanceTypeId: null }), { ok: false, error: MESSAGES.typeRequired })
    assert.deepEqual(validateStartDirect({ ...form, description: 'x'.repeat(4001) }), { ok: false, error: MESSAGES.descriptionLength })
  })
  test('buildStartBody lleva la versión vista y el incidente opcional', () => {
    assert.deepEqual(buildStartBody(4, null), { expectedVersion: 4, incidentId: null })
    assert.deepEqual(buildStartBody(4, 9), { expectedVersion: 4, incidentId: 9 })
  })
  test('openIncidentOptions: solo abiertos, con etiqueta legible', () => {
    const items = [
      { incidentId: 9, title: 'No enciende', statusCode: 'ABIERTO', statusName: 'Abierto' },
      { incidentId: 8, title: 'Ruido', statusCode: 'RESUELTO', statusName: 'Resuelto' },
      { incidentId: 7, title: 'Pantalla', statusCode: 'EN_REPARACION', statusName: 'En reparación' },
      { incidentId: 6, title: 'Disco', statusCode: 'EN_DIAGNOSTICO', statusName: 'En diagnóstico' },
      { incidentId: 5, title: 'Viejo', statusCode: 'CERRADO', statusName: 'Cerrado' },
    ]
    assert.deepEqual(openIncidentOptions(items), [
      { id: 9, label: '#9 No enciende (Abierto)' },
      { id: 7, label: '#7 Pantalla (En reparación)' },
      { id: 6, label: '#6 Disco (En diagnóstico)' },
    ])
  })
  test('startMessage dice a qué estado pasó el activo', () => {
    assert.equal(startMessage('EN_MANTENIMIENTO'), 'Mantenimiento iniciado. El activo pasó a En mantenimiento.')
  })
})

describe('motivo de cancelación: contador', () => {
  test('cuenta el texto recortado y marca el exceso', () => {
    assert.deepEqual(reasonCounter(' abc '), { count: 3, over: false, label: '3/500' })
    assert.deepEqual(reasonCounter('x'.repeat(501)), { count: 501, over: true, label: '501/500' })
  })
})

describe('errores de una acción', () => {
  test('409 de versión: mensaje propio y se ofrece recargar', () => {
    assert.deepEqual(actionError(409, 'El recurso fue modificado por otro usuario mientras tanto. Vuelve a cargarlo e intenta de nuevo.'),
      { kind: 'version', message: MESSAGES.versionConflict })
  })
  test('409 por documentos: el mensaje del servidor tal cual, sin recargar', () => {
    assert.deepEqual(actionError(409, 'El mantenimiento tiene documentos asociados.'),
      { kind: 'documents', message: 'El mantenimiento tiene documentos asociados.' })
  })
  test('cualquier otro error: el mensaje del servidor', () => {
    assert.deepEqual(actionError(400, 'El activo ya tiene un mantenimiento en curso.'),
      { kind: 'error', message: 'El activo ya tiene un mantenimiento en curso.' })
  })
})

// ---------- Commit D: registro retroactivo desde la ficha ----------

describe('performedAtToIso: hoy = instante actual; pasado = mediodía local', () => {
  test('hoy antes de mediodía envía el instante actual (mediodía sería futuro y el backend lo rechaza)', () => {
    const now = new Date(2026, 10, 10, 9, 15)
    const iso = performedAtToIso('2026-11-10', '2026-11-10', now)
    assert.equal(iso, now.toISOString())
    assert.ok(new Date(iso).getTime() <= now.getTime())
  })
  test('hoy por la tarde también envía el instante actual', () => {
    const now = new Date(2026, 10, 10, 18, 40)
    assert.equal(performedAtToIso('2026-11-10', '2026-11-10', now), now.toISOString())
  })
  test('una fecha pasada va a mediodía local', () => {
    assert.equal(performedAtToIso('2026-11-03', '2026-11-10', new Date(2026, 10, 10, 9, 15)), dateInputToIso('2026-11-03'))
  })
})

describe('validateRecord (POST /api/maintenance/record)', () => {
  const today = '2026-11-10'
  const now = new Date(2026, 10, 10, 9, 15)
  const form = {
    assetId: 3,
    maintenanceTypeId: 1,
    date: '2026-11-03',
    startDate: '',
    description: ' Se cambió la fuente ',
    partsUsed: ' Fuente 500 W ',
    cost: '850.50',
    nextDate: '',
    performedBy: null,
    incidentId: null,
  }

  test('cuerpo completo; inicio omitido = el backend usa la fecha de realización', () => {
    assert.deepEqual(validateRecord(form, today, now), {
      ok: true,
      value: {
        assetId: 3,
        maintenanceTypeId: 1,
        performedAt: dateInputToIso('2026-11-03'),
        startedAt: null,
        description: 'Se cambió la fuente',
        partsUsed: 'Fuente 500 W',
        cost: 850.5,
        nextMaintenanceAt: null,
        performedBy: null,
        incidentId: null,
      },
    })
  })

  test('hoy antes de mediodía: performedAt no queda en el futuro', () => {
    const result = validateRecord({ ...form, date: today }, today, now)
    assert.equal(result.ok, true)
    if (result.ok) assert.ok(new Date(result.value.performedAt).getTime() <= now.getTime())
  })

  test('inicio en un día anterior va a mediodía; el mismo día se omite', () => {
    const before = validateRecord({ ...form, startDate: '2026-11-01' }, today, now)
    assert.equal(before.ok, true)
    if (before.ok) assert.equal(before.value.startedAt, dateInputToIso('2026-11-01'))
    const same = validateRecord({ ...form, startDate: '2026-11-03' }, today, now)
    assert.equal(same.ok, true)
    if (same.ok) assert.equal(same.value.startedAt, null)
  })

  test('próximo posterior a la fecha de realización, a mediodía local', () => {
    const result = validateRecord({ ...form, nextDate: '2027-05-03' }, today, now)
    assert.equal(result.ok, true)
    if (result.ok) assert.equal(result.value.nextMaintenanceAt, dateInputToIso('2027-05-03'))
  })

  test('mismos mensajes que el backend', () => {
    assert.deepEqual(validateRecord({ ...form, maintenanceTypeId: null }, today, now), { ok: false, error: MESSAGES.typeRequired })
    assert.deepEqual(validateRecord({ ...form, date: '' }, today, now), { ok: false, error: MESSAGES.performedRequired })
    assert.deepEqual(validateRecord({ ...form, date: '2026-11-11' }, today, now), { ok: false, error: MESSAGES.performedFuture })
    assert.deepEqual(validateRecord({ ...form, startDate: '2026-11-04' }, today, now), { ok: false, error: MESSAGES.startedAfter })
    assert.deepEqual(validateRecord({ ...form, description: '  ' }, today, now), { ok: false, error: MESSAGES.recordDescriptionRequired })
    assert.deepEqual(validateRecord({ ...form, cost: '1.255' }, today, now), { ok: false, error: MESSAGES.costDecimals })
    assert.equal(MESSAGES.performedFuture, 'La fecha de realización no puede ser futura.')
    assert.equal(MESSAGES.recordDescriptionRequired, 'Describe qué se hizo en el mantenimiento.')
  })

  test('próximo anterior o igual a la fecha de realización se rechaza', () => {
    assert.deepEqual(validateRecord({ ...form, nextDate: '2026-11-03' }, today, now), { ok: false, error: MESSAGES.nextAfterPerformed })
    assert.deepEqual(validateRecord({ ...form, nextDate: '2026-11-01' }, today, now), { ok: false, error: MESSAGES.nextAfterPerformed })
  })
})

describe('allIncidentOptions: registro retroactivo liga incidentes en cualquier estado', () => {
  test('incluye resueltos y cerrados', () => {
    assert.deepEqual(
      allIncidentOptions([
        { incidentId: 9, title: 'No enciende', statusCode: 'ABIERTO', statusName: 'Abierto' },
        { incidentId: 5, title: 'Viejo', statusCode: 'CERRADO', statusName: 'Cerrado' },
      ]),
      [{ id: 9, label: '#9 No enciende (Abierto)' }, { id: 5, label: '#5 Viejo (Cerrado)' }],
    )
  })
})

// ---------- Commit E: aviso en la baja del activo ----------

describe('disposalMaintenanceNotice: mantenimientos abiertos al dar de baja', () => {
  const item = (id: number, status: MaintenanceStatus) => ({ maintenanceRecordId: id, status })

  test('sin abiertos: sin aviso ni bloqueo', () => {
    assert.deepEqual(disposalMaintenanceNotice([]), { blocked: false, inProgressId: null, blockMessage: null, scheduledCount: 0, scheduledMessage: null })
  })
  test('un EN_CURSO bloquea, con enlace a su detalle', () => {
    const n = disposalMaintenanceNotice([item(11, 'EN_CURSO')])
    assert.equal(n.blocked, true)
    assert.equal(n.inProgressId, 11)
    assert.equal(n.blockMessage, 'Este equipo tiene un mantenimiento en curso. Ciérralo o cancélalo antes de darlo de baja.')
  })
  test('programados: no bloquea y cuenta N real (singular y plural)', () => {
    assert.equal(disposalMaintenanceNotice([item(1, 'PROGRAMADO')]).scheduledMessage, 'Se cancelará 1 mantenimiento programado.')
    const n = disposalMaintenanceNotice([item(1, 'PROGRAMADO'), item(2, 'PROGRAMADO'), item(3, 'PROGRAMADO')])
    assert.equal(n.blocked, false)
    assert.equal(n.scheduledCount, 3)
    assert.equal(n.scheduledMessage, 'Se cancelarán 3 mantenimientos programados.')
  })
  test('EN_CURSO y programados a la vez: bloquea y también informa los programados; ignora otros estados', () => {
    const n = disposalMaintenanceNotice([item(5, 'PROGRAMADO'), item(6, 'EN_CURSO'), item(7, 'COMPLETADO'), item(8, 'CANCELADO')])
    assert.equal(n.blocked, true)
    assert.equal(n.inProgressId, 6)
    assert.equal(n.scheduledCount, 1)
  })
})

// ---------- C1: resolver el incidente al completar exige incidents.resolve ----------

describe('canResolveIncident: correctivo, incidente abierto y permiso incidents.resolve', () => {
  const open = { maintenanceTypeCode: 'CORRECTIVO', incident: { id: 9, status: 'EN_REPARACION', title: 'Falla' } }
  const withResolve = (code: string) => code === 'incidents.resolve'
  const without = () => false

  test('con el permiso: se ofrece', () => {
    assert.equal(canResolveIncident(open, withResolve), true)
  })
  test('sin incidents.resolve (p. ej. maintenance.manage delegado): no se ofrece', () => {
    assert.equal(canResolveIncident(open, without), false)
  })
  test('preventivo o incidente cerrado: no se ofrece aunque tenga el permiso', () => {
    assert.equal(canResolveIncident({ ...open, maintenanceTypeCode: 'PREVENTIVO' }, withResolve), false)
    assert.equal(canResolveIncident({ ...open, incident: { id: 9, status: 'RESUELTO', title: 'Falla' } }, withResolve), false)
    assert.equal(canResolveIncident({ ...open, incident: null }, withResolve), false)
  })
})
