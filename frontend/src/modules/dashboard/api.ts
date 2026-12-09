import { http } from '../../shared/api/http'
import type { DashboardHistory, DashboardOperations, DashboardSummary } from './types'

export const dashboardApi = {
  summary: () => http.get<DashboardSummary>('/api/dashboard/summary'),
  history: (months: number) => http.get<DashboardHistory>(`/api/dashboard/history?months=${months}`),
  operations: () => http.get<DashboardOperations>('/api/dashboard/operations'),
}
