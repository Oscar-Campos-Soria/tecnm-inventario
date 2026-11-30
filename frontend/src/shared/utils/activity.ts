// Un cambio en la vida de un incidente o ticket (GET /api/incidents|tickets/{id}/timeline).
export interface ActivityEvent {
  id: number
  at: string
  source: string
  action: 'INSERT' | 'UPDATE' | 'DELETE'
  performedBy: string | null
  status: string | null
  assignedTo: string | null
  priority: string | null
  note: string | null
}

// "3 días 4 h", "2 h 15 min", "menos de 1 min": duración entre dos fechas ISO (fin = ahora si falta).
export function formatDuration(fromIso: string, toIso?: string | null, now = Date.now()): string {
  const from = new Date(fromIso).getTime()
  const to = toIso ? new Date(toIso).getTime() : now
  if (Number.isNaN(from) || Number.isNaN(to) || to < from) return '—'
  const minutes = Math.floor((to - from) / 60000)
  if (minutes < 1) return 'menos de 1 min'
  const days = Math.floor(minutes / 1440)
  const hours = Math.floor((minutes % 1440) / 60)
  const mins = minutes % 60
  if (days > 0) return hours > 0 ? `${days} ${days === 1 ? 'día' : 'días'} ${hours} h` : `${days} ${days === 1 ? 'día' : 'días'}`
  return hours > 0 ? (mins > 0 ? `${hours} h ${mins} min` : `${hours} h`) : `${mins} min`
}

// Primera vez que alguien quedó asignado, para medir cuánto tardó en atenderse.
export function firstAssignment(events: ActivityEvent[]): ActivityEvent | undefined {
  return events.find((e) => e.assignedTo !== null)
}
