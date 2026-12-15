// Conexión SignalR del hub de notificaciones: solo recibe { unread }.
// Respaldo: si no conecta, consulta GET /api/notifications/unread-count cada 30 s.
// Al cerrar sesión se detiene y no vuelve a conectar.

import * as signalR from '@microsoft/signalr'
import { notificationsApi } from '../api/notifications'

export interface NotificationConnection {
  on(event: string, handler: (...args: never[]) => void): void
  onclose(handler: () => void): void
  start(): Promise<void>
  stop(): Promise<void>
}

export interface NotificationsRealtimeOptions {
  hubUrl?: string
  pollIntervalMs?: number
  restartDelayMs?: number
  buildConnection?: (url: string) => NotificationConnection
  fetchUnread?: () => Promise<number>
  setIntervalImpl?: (handler: () => void, ms: number) => ReturnType<typeof setInterval>
  clearIntervalImpl?: (id: ReturnType<typeof setInterval>) => void
  setTimeoutImpl?: (handler: () => void, ms: number) => ReturnType<typeof setTimeout>
  clearTimeoutImpl?: (id: ReturnType<typeof setTimeout>) => void
}

/**
 * Mantiene el contador de no leídos en vivo por SignalR y, mientras no haya conexión,
 * lo consulta cada 30 s. Los errores de red o del hub nunca rompen la interfaz.
 */
export class NotificationsRealtime {
  private connection: NotificationConnection | null = null
  private active = false
  private connected = false
  private pollTimer: ReturnType<typeof setInterval> | null = null
  private restartTimer: ReturnType<typeof setTimeout> | null = null

  private readonly hubUrl: string
  private readonly pollIntervalMs: number
  private readonly restartDelayMs: number
  private readonly buildConnection: (url: string) => NotificationConnection
  private readonly fetchUnread: () => Promise<number>
  private readonly setIntervalImpl: (handler: () => void, ms: number) => ReturnType<typeof setInterval>
  private readonly clearIntervalImpl: (id: ReturnType<typeof setInterval>) => void
  private readonly setTimeoutImpl: (handler: () => void, ms: number) => ReturnType<typeof setTimeout>
  private readonly clearTimeoutImpl: (id: ReturnType<typeof setTimeout>) => void

  constructor(
    private readonly onUnread: (count: number) => void,
    options: NotificationsRealtimeOptions = {},
  ) {
    this.hubUrl = options.hubUrl ?? '/hubs/notifications'
    this.pollIntervalMs = options.pollIntervalMs ?? 30_000
    this.restartDelayMs = options.restartDelayMs ?? 5_000
    this.buildConnection =
      options.buildConnection ??
      ((url) =>
        new signalR.HubConnectionBuilder()
          .withUrl(url, { withCredentials: true })
          .withAutomaticReconnect()
          .build())
    this.fetchUnread = options.fetchUnread ?? (() => notificationsApi.unreadCount().then((r) => r.unread))
    this.setIntervalImpl = options.setIntervalImpl ?? ((handler, ms) => setInterval(handler, ms))
    this.clearIntervalImpl = options.clearIntervalImpl ?? ((id) => clearInterval(id))
    this.setTimeoutImpl = options.setTimeoutImpl ?? ((handler, ms) => setTimeout(handler, ms))
    this.clearTimeoutImpl = options.clearTimeoutImpl ?? ((id) => clearTimeout(id))
  }

  get isConnected(): boolean {
    return this.connected
  }

  /** Arranca la conexión y, si falla, el respaldo por consulta. Idempotente. */
  async start(): Promise<void> {
    if (this.active) return
    this.active = true
    this.connection = this.buildConnection(this.hubUrl)
    this.connection.on('unread', (payload: unknown) => {
      const count = (payload as { unread?: number } | null)?.unread
      if (typeof count === 'number') this.onUnread(count)
    })
    this.connection.onclose(() => {
      this.connected = false
      if (this.active) this.scheduleRestartAndPoll()
    })
    await this.connect()
  }

  private async connect(): Promise<void> {
    const connection = this.connection
    if (!connection || !this.active) return
    try {
      await connection.start()
      if (!this.active) {
        await connection.stop().catch(() => {})
        return
      }
      this.connected = true
      this.stopPolling()
    } catch {
      this.connected = false
      if (this.active) this.scheduleRestartAndPoll()
    }
  }

  private scheduleRestartAndPoll(): void {
    this.startPolling()
    if (this.restartTimer !== null) return
    this.restartTimer = this.setTimeoutImpl(() => {
      this.restartTimer = null
      if (this.active && !this.connected) void this.connect()
    }, this.restartDelayMs)
  }

  private startPolling(): void {
    if (this.pollTimer !== null) return
    this.pollTimer = this.setIntervalImpl(() => {
      if (!this.active || this.connected) return
      this.fetchUnread()
        .then((count) => {
          if (this.active) this.onUnread(count)
        })
        .catch(() => {})
    }, this.pollIntervalMs)
  }

  private stopPolling(): void {
    if (this.pollTimer !== null) {
      this.clearIntervalImpl(this.pollTimer)
      this.pollTimer = null
    }
  }

  /** Detiene todo (cierre de sesión o desmontaje): no se reconecta ni consulta más. */
  async stop(): Promise<void> {
    this.active = false
    this.connected = false
    this.stopPolling()
    if (this.restartTimer !== null) {
      this.clearTimeoutImpl(this.restartTimer)
      this.restartTimer = null
    }
    const connection = this.connection
    this.connection = null
    if (connection) await connection.stop().catch(() => {})
  }
}

// Instancia compartida por la app: la campana la arranca; useAuth la detiene al cerrar sesión.
let shared: NotificationsRealtime | null = null

export function startNotificationsRealtime(onUnread: (count: number) => void): NotificationsRealtime {
  shared = new NotificationsRealtime(onUnread)
  void shared.start()
  return shared
}

export async function disconnectNotificationsRealtime(): Promise<void> {
  const current = shared
  shared = null
  if (current) await current.stop()
}
