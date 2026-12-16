/**
 * Avisos en tiempo real (SignalR, hub /api/hubs/inventory). Una sola conexión compartida
 * por las pantallas que escuchan; se abre con la primera y se cierra con la última.
 * La sesión va en las cookies (como en http.ts). Si no conecta, las pantallas siguen con
 * su recarga periódica.
 */
import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'

const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? ''

const connection = new HubConnectionBuilder()
  .withUrl(`${BASE_URL}/api/hubs/inventory`, { withCredentials: true })
  .withAutomaticReconnect()
  .configureLogging(LogLevel.Warning)
  .build()

let listeners = 0

/** Se llama con el assetId cada vez que alguien mueve, asigna o devuelve un equipo. Devuelve la función para dejar de escuchar. */
export function onAssetChanged(handler: (assetId: number) => void): () => void {
  connection.on('assetChanged', handler)
  if (listeners++ === 0 && connection.state === HubConnectionState.Disconnected) {
    connection.start().catch(() => {
      // Sin tiempo real: queda la recarga periódica de cada pantalla.
    })
  }
  return () => {
    connection.off('assetChanged', handler)
    if (--listeners === 0) void connection.stop()
  }
}
