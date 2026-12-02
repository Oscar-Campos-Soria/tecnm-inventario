import { http } from '../../shared/api/http'
import type { DashboardHistory, DashboardSummary } from './types'

export const dashboardApi = {
  summary: () => http.get<DashboardSummary>('/api/dashboard/summary'),
  history: (months: number) => http.get<DashboardHistory>(`/api/dashboard/history?months=${months}`),
}
