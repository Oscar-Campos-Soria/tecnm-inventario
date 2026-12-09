/**
 * Cliente HTTP base (Axios) para consumir la API (.NET 10).
 *
 * - sesión en cookies HttpOnly (tecnm_at / tecnm_rt): el JS nunca ve el token
 * - mismo origen: en desarrollo el proxy de Vite manda /api a :5112
 *   (vite.config.ts); por eso BASE_URL es '' por defecto
 * - header X-CSRF-Token (copia de la cookie tecnm_csrf) en métodos que escriben
 * - ante un 401 renueva la sesión una sola vez (POST /api/auth/refresh), compartida entre
 *   peticiones y entre pestañas (navigator.locks), y reintenta UNA vez; si el reintento da 401,
 *   avisa a useAuth y lleva al login una sola vez. Un 429, un error de red o del servidor al
 *   renovar NO cierran la sesión: la petición falla con su mensaje.
 * - errores: mensajes en español por estado (./problem.ts, docs/FRONTEND-PENDIENTES-SEGURIDAD.md)
 */

import axios from 'axios'
import type { AxiosRequestConfig, AxiosResponse } from 'axios'
import { NETWORK_ERROR, SESSION_EXPIRED, problemFrom } from './problem'

const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? ''

const CSRF_COOKIE = 'tecnm_csrf'
const CSRF_HEADER = 'X-CSRF-Token'
const SAFE_METHODS = ['GET', 'HEAD', 'OPTIONS']

// Rutas que no deben disparar el refresh automático ante un 401
// (son las que abren, renuevan o cierran la sesión).
const NO_REFRESH_PATHS = ['/api/auth/refresh', '/api/auth/logout']

// Instancia única. validateStatus acepta todo: el manejo por estado (401, ProblemDetails) es
// de este archivo, no de Axios. withXSRFToken false: el CSRF es el header propio de arriba.
const client = axios.create({
  baseURL: BASE_URL,
  withCredentials: true,
  withXSRFToken: false,
  validateStatus: () => true,
})

/** Perfil de la sesión (GET /api/auth/me); no incluye el token. */
export interface AuthSession {
  userId: number
  username: string
  email: string
  firstName: string
  lastName: string
  roleCode: string
  roleName: string
  permissions: string[]
}

export interface DownloadedFile {
  blob: Blob
  fileName: string
}

// Nombre de archivo del header Content-Disposition
// ("attachment; filename=foto.jpg"); "documento" si no viene.
function fileNameFrom(disposition: string | null): string {
  const match = /filename\*?=(?:UTF-\d''|")?([^";]+)/i.exec(disposition ?? '')
  if (!match?.[1]) return 'documento'
  try {
    return decodeURIComponent(match[1])
  } catch {
    return match[1]
  }
}

export class ApiError extends Error {
  public readonly status: number
  // Errores de validación por campo (extensión "errors" de los ProblemDetails del backend).
  public readonly errors?: Record<string, string[]>
  // 429: segundos de Retry-After, para que la pantalla bloquee el botón ese tiempo.
  public readonly retryAfterSeconds?: number

  constructor(
    message: string,
    status: number,
    errors?: Record<string, string[]>,
    retryAfterSeconds?: number,
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.errors = errors
    this.retryAfterSeconds = retryAfterSeconds
  }
}

async function toApiError(response: AxiosResponse): Promise<ApiError> {
  let body: unknown = response.data
  // Descargas (responseType blob): el cuerpo del error llega como Blob; se lee como texto JSON.
  if (body instanceof Blob) {
    try {
      body = JSON.parse(await body.text())
    } catch {
      body = undefined
    }
  }
  const retryAfter = (response.headers['retry-after'] as string | undefined) ?? null
  const problem = problemFrom(response.status, body, retryAfter)
  return new ApiError(problem.message, response.status, problem.errors, problem.retryAfterSeconds)
}

function readCookie(name: string): string | null {
  const prefix = `${name}=`
  const entry = document.cookie.split('; ').find((c) => c.startsWith(prefix))
  return entry ? decodeURIComponent(entry.slice(prefix.length)) : null
}

// useAuth registra aquí cómo limpiar su estado cuando la sesión se pierde y cómo recargar
// el perfil tras renovarla (el token nuevo puede traer otro rol), sin depender de Vue.
let onSessionLost: (() => void) | null = null
let onSessionRefreshed: (() => void) | null = null

export function setSessionLostHandler(handler: (() => void) | null): void {
  onSessionLost = handler
}

export function setSessionRefreshedHandler(handler: (() => void) | null): void {
  onSessionRefreshed = handler
}

// Varias peticiones pueden fallar a la vez: se avisa y se navega una sola vez.
// Se rearma con el siguiente login correcto.
let sessionLostNotified = false

function sessionLost(): void {
  if (sessionLostNotified) return
  sessionLostNotified = true
  onSessionLost?.()
  if (!window.location.pathname.startsWith('/login')) {
    // Conserva a dónde iba para volver ahí después de iniciar sesión.
    const from = window.location.pathname + window.location.search
    window.location.href = `/login?redirect=${encodeURIComponent(from)}`
  }
}

// ok: renovada. expired: 401 (definitivo o la gracia de otra pestaña: se reintenta igual).
// failed: 429, red o servidor; la petición falla con ese error y la sesión sigue.
type RefreshResult = { kind: 'ok' } | { kind: 'expired' } | { kind: 'failed'; error: ApiError }

function callRefresh(): Promise<RefreshResult> {
  return client
    .post('/api/auth/refresh', undefined, { headers: csrfHeaders('POST') })
    .then(async (response): Promise<RefreshResult> => {
      if (response.status >= 200 && response.status < 300) return { kind: 'ok' }
      if (response.status === 401) return { kind: 'expired' }
      return { kind: 'failed', error: await toApiError(response) }
    })
    .catch((): RefreshResult => ({ kind: 'failed', error: new ApiError(NETWORK_ERROR, 0) }))
}

// Entre pestañas: el lock serializa los refresh (no los fusiona). navigator.locks solo existe
// en contextos seguros (HTTPS o localhost); sin él queda la promesa por pestaña.
function refreshExclusively(): Promise<RefreshResult> {
  return navigator.locks ? navigator.locks.request('tecnm-refresh', callRefresh) : callRefresh()
}

// Una sola renovación en vuelo por pestaña: varias peticiones con 401 esperan la misma.
let refreshInFlight: Promise<RefreshResult> | null = null

function refreshSession(): Promise<RefreshResult> {
  refreshInFlight ??= refreshExclusively().finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

function csrfHeaders(method: string): Record<string, string> {
  if (SAFE_METHODS.includes(method.toUpperCase())) return {}
  const token = readCookie(CSRF_COOKIE)
  return token ? { [CSRF_HEADER]: token } : {}
}

// Petición con cookies + CSRF y, ante un 401, un refresh y UN reintento.
async function send(path: string, config: AxiosRequestConfig = {}): Promise<AxiosResponse> {
  const method = config.method ?? 'GET'
  // Una clave por acción; el reintento tras 401 la reutiliza (el 401 llega antes de ejecutar nada).
  const idempotency = SAFE_METHODS.includes(method.toUpperCase()) ? {} : { 'Idempotency-Key': crypto.randomUUID() }
  const doRequest = () =>
    client
      .request({
        ...config,
        url: path,
        headers: { ...csrfHeaders(method), ...idempotency, ...config.headers },
      })
      .catch(() => {
        throw new ApiError(NETWORK_ERROR, 0)
      })

  const response = await doRequest()
  if (response.status !== 401 || NO_REFRESH_PATHS.includes(path)) {
    return response
  }

  const refresh = await refreshSession()
  if (refresh.kind === 'failed') throw refresh.error
  if (refresh.kind === 'ok') onSessionRefreshed?.()
  // Tras un 401 del refresh también se reintenta: otra pestaña pudo rotar ya las cookies.
  return doRequest()
}

// En las rutas de sesión un 401 es un error normal (credenciales inválidas, refresh vencido)
// que la pantalla muestra; en el resto, tras el reintento, la sesión terminó.
async function ensureOk(response: AxiosResponse, path: string): Promise<void> {
  if (response.status === 401 && !NO_REFRESH_PATHS.includes(path)) {
    sessionLost()
    throw new ApiError(SESSION_EXPIRED, response.status)
  }
  if (response.status < 200 || response.status >= 300) throw await toApiError(response)
}

async function handleResponse<T>(response: AxiosResponse, path: string): Promise<T> {
  await ensureOk(response, path)
  if (response.status === 204) {
    return undefined as T
  }
  return response.data as T
}

function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  return send(path, { method, data: body, headers: { 'Content-Type': 'application/json' } }).then((response) =>
    handleResponse<T>(response, path),
  )
}

export const http = {
  get<T>(path: string): Promise<T> {
    return request<T>('GET', path)
  },
  post<T>(path: string, body?: unknown): Promise<T> {
    return request<T>('POST', path, body)
  },
  put<T>(path: string, body?: unknown): Promise<T> {
    return request<T>('PUT', path, body)
  },
  // PATCH (cambios de estado): mismo cuerpo JSON que PUT.
  patch<T>(path: string, body?: unknown): Promise<T> {
    return request<T>('PATCH', path, body)
  },
  delete<T>(path: string): Promise<T> {
    return request<T>('DELETE', path)
  },
  // POST multipart (evidencias): el navegador fija Content-Type
  // con el boundary del FormData, así que no se envía desde aquí.
  async postForm<T>(path: string, formData: FormData): Promise<T> {
    return handleResponse<T>(await send(path, { method: 'POST', data: formData }), path)
  },
  // Descarga binaria (evidencias): misma lógica de 401 y errores que el resto.
  // El llamador revoca el blob URL tras usarlo.
  async download(path: string): Promise<DownloadedFile> {
    const response = await send(path, { responseType: 'blob' })
    await ensureOk(response, path)
    return {
      blob: response.data as Blob,
      fileName: fileNameFrom((response.headers['content-disposition'] as string | undefined) ?? null),
    }
  },
}
