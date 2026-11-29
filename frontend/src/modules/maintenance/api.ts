import { http } from '../../shared/api/http'
import { filtersToQuery } from './logic'
import type { IncidentOptionSource } from './logic'
import type {
  CancelMaintenanceBody,
  CancelMaintenanceResponse,
  CompleteMaintenanceBody,
  CompleteMaintenanceResponse,
  DeleteMaintenanceResponse,
  MaintenanceDetail,
  MaintenanceFilters,
  MaintenanceListItem,
  MaintenanceSchedule,
  MaintenanceTechnician,
  PagedResult,
  RecordMaintenanceBody,
  RecordMaintenanceResponse,
  ScheduleMaintenanceBody,
  ScheduleMaintenanceResponse,
  StartDirectMaintenanceBody,
  StartMaintenanceBody,
  StartMaintenanceResponse,
  UpdateMaintenanceBody,
  UpdateMaintenanceResponse,
} from './types'

// API de mantenimiento (backend/Features/Maintenance/MaintenanceController.cs).
// Permisos: lectura maintenance.view; escritura y técnicos maintenance.manage;
// borrar maintenance.delete. La versión vista va siempre en las escrituras.
export const maintenanceApi = {
  list(filters: MaintenanceFilters) {
    return http.get<PagedResult<MaintenanceListItem>>(`/api/maintenance${filtersToQuery(filters)}`)
  },
  get(id: number) {
    return http.get<MaintenanceDetail>(`/api/maintenance/${id}`)
  },
  // Vencidos, próximos y preventivos sin programar dentro de `days` días (1-365).
  schedule(days: number) {
    return http.get<MaintenanceSchedule>(`/api/maintenance/schedule?days=${days}`)
  },
  technicians() {
    return http.get<MaintenanceTechnician[]>('/api/maintenance/technicians')
  },
  // Programar: queda PROGRAMADO.
  create(body: ScheduleMaintenanceBody) {
    return http.post<ScheduleMaintenanceResponse>('/api/maintenance', body)
  },
  // Registro retroactivo de algo ya hecho: nace COMPLETADO y no cambia el estado del activo.
  record(body: RecordMaintenanceBody) {
    return http.post<RecordMaintenanceResponse>('/api/maintenance/record', body)
  },
  // Iniciar sin programar: queda EN_CURSO y el activo pasa a EN_MANTENIMIENTO.
  startDirect(body: StartDirectMaintenanceBody) {
    return http.post<StartMaintenanceResponse>('/api/maintenance/start', body)
  },
  start(id: number, body: StartMaintenanceBody) {
    return http.post<StartMaintenanceResponse>(`/api/maintenance/${id}/start`, body)
  },
  complete(id: number, body: CompleteMaintenanceBody) {
    return http.post<CompleteMaintenanceResponse>(`/api/maintenance/${id}/complete`, body)
  },
  cancel(id: number, body: CancelMaintenanceBody) {
    return http.post<CancelMaintenanceResponse>(`/api/maintenance/${id}/cancel`, body)
  },
  update(id: number, body: UpdateMaintenanceBody) {
    return http.put<UpdateMaintenanceResponse>(`/api/maintenance/${id}`, body)
  },
  remove(id: number, expectedVersion: number) {
    return http.delete<DeleteMaintenanceResponse>(`/api/maintenance/${id}?expectedVersion=${expectedVersion}`)
  },
  catalogs() {
    return http.get<{ maintenanceTypes: { id: number; code: string; name: string }[] }>('/api/catalogs')
  },
  // Incidentes del activo para ligarlos (GET /api/incidents exige incidents.view).
  // onlyOpen: al iniciar solo valen los abiertos; al registrar algo ya hecho, cualquiera.
  incidents(assetId: number, onlyOpen: boolean) {
    return http
      .get<PagedResult<IncidentOptionSource>>(`/api/incidents?assetId=${assetId}${onlyOpen ? '&onlyOpen=true' : ''}&pageSize=50`)
      .then((page) => page.items)
  },
  searchAssets(search: string) {
    return http
      .get<PagedResult<{ assetId: number; inventoryCode: string; assetTypeName: string }>>(`/api/assets?pageSize=10&search=${encodeURIComponent(search)}`)
      .then((page) => page.items)
  },
}
