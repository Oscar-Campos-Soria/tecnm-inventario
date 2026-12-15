// Lógica pura de los avisos: agrupar por tipo, títulos en español y decisión del sonido.
// Sin Vue ni DOM para poder probarla con `node --test`.

export interface NotificationLike {
  type: string
  readAt?: string | null
}

export interface NotificationGroupView<T extends NotificationLike> {
  type: string
  title: string
  unread: number
  items: T[]
}

const GROUP_TITLES: Record<string, string> = {
  'ticket.created': 'Tickets nuevos',
  'ticket.assigned': 'Tickets asignados',
  'ticket.commented': 'Comentarios en tickets',
  'ticket.resolved': 'Tickets resueltos',
  'ticket.autoclosed': 'Tickets cerrados automáticamente',
  'ticket.unassigned': 'Tickets sin asignar',
  'incident.created': 'Incidentes reportados',
  'incident.assigned': 'Incidentes asignados',
  'incident.status': 'Incidentes en reparación',
  'incident.resolved': 'Incidentes resueltos',
  'incident.unassigned': 'Incidentes sin asignar',
  'maintenance.scheduled': 'Mantenimientos programados',
  'maintenance.completed': 'Mantenimientos completados',
  'maintenance.cancelled': 'Mantenimientos cancelados',
  'maintenance.overdue': 'Mantenimientos vencidos',
  'asset.assigned': 'Equipos asignados',
  'asset.returned': 'Equipos devueltos',
  'voucher.pending': 'Vales pendientes de firma',
  'voucher.signed': 'Vales firmados',
  'inventory.differences': 'Diferencias en levantamientos',
  'user.imported': 'Usuarios importados',
  'user.role_changed': 'Cambios de rol',
  'warranty.expiring': 'Garantías por vencer',
  'disposal.acta_pending': 'Bajas pendientes de acta',
}

/** Título visible del grupo; nunca devuelve el nombre técnico del tipo. */
export function groupTitle(type: string): string {
  return GROUP_TITLES[type] ?? 'Avisos'
}

/** Agrupa por tipo conservando el orden de llegada y cuenta los no leídos de cada grupo. */
export function groupNotifications<T extends NotificationLike>(items: T[]): NotificationGroupView<T>[] {
  const map = new Map<string, NotificationGroupView<T>>()
  for (const item of items) {
    let group = map.get(item.type)
    if (!group) {
      group = { type: item.type, title: groupTitle(item.type), unread: 0, items: [] }
      map.set(item.type, group)
    }
    group.items.push(item)
    if (!item.readAt) group.unread++
  }
  return [...map.values()]
}

export const SOUND_STORAGE_KEY = 'tecnm.notificaciones.sonido'

interface ReadableStorage {
  getItem(key: string): string | null
  setItem(key: string, value: string): void
}

/** Preferencia de sonido del navegador; apagado por omisión. */
export function soundEnabled(storage: Pick<ReadableStorage, 'getItem'>): boolean {
  try {
    return storage.getItem(SOUND_STORAGE_KEY) === '1'
  } catch {
    return false
  }
}

export function setSoundEnabled(storage: Pick<ReadableStorage, 'setItem'>, enabled: boolean): void {
  try {
    storage.setItem(SOUND_STORAGE_KEY, enabled ? '1' : '0')
  } catch {
    // Almacenamiento no disponible (modo privado): la preferencia no persiste.
  }
}

/** Solo suena si la preferencia está activa y el contador de no leídos subió. */
export function shouldPlaySound(previousUnread: number, nextUnread: number, enabled: boolean): boolean {
  return enabled && nextUnread > previousUnread
}

/** Tamaño de página del historial. */
export const HISTORY_PAGE_SIZE = 20
