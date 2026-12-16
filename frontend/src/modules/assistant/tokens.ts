// Formato y suma de tokens del chat (backend viejo: los campos faltan y cuentan como 0 / false).
const fmt = new Intl.NumberFormat('es-MX')

export function tokenLabel(tokens?: number | null, fromCache?: boolean | null): string {
  const n = Number.isFinite(tokens) ? Math.max(0, tokens as number) : 0
  return fromCache ? 'desde caché · 0 tokens' : `${fmt.format(n)} ${n === 1 ? 'token' : 'tokens'}`
}

export function conversationTokens(messages: { tokens?: number | null }[]): number {
  return messages.reduce((sum, m) => sum + (Number.isFinite(m.tokens) ? (m.tokens as number) : 0), 0)
}

export function conversationLabel(total: number): string {
  return `Esta conversación: ${fmt.format(total)} tokens`
}

export const GREETINGS = [
  '¡Hola! Soy Tecsito. ¿En qué te echo una mano?',
  '¡Qué gusto verte! Dime qué necesitas.',
  '¡Hola! Pregúntame lo que quieras del sistema.',
  '¡Buen día! Aquí Tecsito, listo para ayudarte.',
  '¡Hola! Cuéntame qué pasa y lo vemos juntos.',
]

export function pickGreeting(rand: () => number = Math.random): string {
  return GREETINGS[Math.min(GREETINGS.length - 1, Math.floor(rand() * GREETINGS.length))]!
}
