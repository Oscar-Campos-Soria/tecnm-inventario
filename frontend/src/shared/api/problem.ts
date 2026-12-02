/**
 * Qué mensaje ve el usuario ante una respuesta de error de la API (lógica pura, sin
 * fetch ni DOM: se prueba con node --test). Contrato en docs/FRONTEND-PENDIENTES-SEGURIDAD.md §7.
 *
 * El discriminador es la presencia de `detail`: los errores del backend (middleware) lo traen;
 * los ProblemDetails automáticos de ASP.NET (JSON mal formado, binding) no, y su `title` y
 * `errors` están en inglés y son técnicos, así que se descartan y se usa el texto por estado.
 */

export const NETWORK_ERROR = 'No se pudo conectar con el servidor. Revisa tu conexión e inténtalo de nuevo.'
export const SESSION_EXPIRED = 'Tu sesión expiró. Inicia sesión de nuevo.'

const STATUS_MESSAGES: Record<number, string> = {
  400: 'Los datos enviados no son válidos.',
  403: 'No tienes permiso para realizar esta acción.',
  404: 'No se encontró lo que buscas.',
  409: 'Hubo un conflicto con los datos actuales. Recarga e inténtalo de nuevo.',
  413: 'El archivo supera el tamaño máximo permitido.',
}

export function statusMessage(status: number): string {
  if (STATUS_MESSAGES[status]) return STATUS_MESSAGES[status]
  return status >= 500 ? 'Ocurrió un error en el servidor.' : 'No se pudo completar la solicitud.'
}

/** Segundos de la cabecera Retry-After (solo la forma numérica, que es la que manda la API). */
export function parseRetryAfter(header: string | null): number | undefined {
  if (header === null || !/^\s*\d+\s*$/.test(header)) return undefined
  return Number(header.trim())
}

export function rateLimitMessage(seconds?: number): string {
  if (seconds === undefined) return 'Demasiados intentos. Espera unos minutos e inténtalo de nuevo.'
  return `Demasiados intentos. Espera ${seconds} ${seconds === 1 ? 'segundo' : 'segundos'}.`
}

export interface ProblemInfo {
  message: string
  errors?: Record<string, string[]>
  retryAfterSeconds?: number
}

function firstValidationError(errors: unknown): string | undefined {
  if (!errors || typeof errors !== 'object') return undefined
  for (const messages of Object.values(errors as Record<string, unknown>)) {
    if (Array.isArray(messages) && typeof messages[0] === 'string') return messages[0]
  }
  return undefined
}

/**
 * @param body cuerpo ya interpretado como JSON, o `undefined` si no venía o no era JSON.
 * @param retryAfter cabecera Retry-After tal cual.
 */
export function problemFrom(status: number, body: unknown, retryAfter: string | null): ProblemInfo {
  if (status === 429) {
    const seconds = parseRetryAfter(retryAfter)
    return { message: rateLimitMessage(seconds), retryAfterSeconds: seconds }
  }

  const problem = body && typeof body === 'object' ? (body as Record<string, unknown>) : undefined
  if (typeof problem?.detail === 'string' && problem.detail) {
    const errors = problem.errors as Record<string, string[]> | undefined
    return { message: firstValidationError(errors) ?? problem.detail, errors }
  }

  return { message: statusMessage(status) }
}
