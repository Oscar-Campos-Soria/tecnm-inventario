import { ref } from 'vue'
import { ApiError } from '../../shared/api/http'
import { maintenanceApi } from './api'
import { actionError } from './logic'
import type { CatalogOption } from './logic'

export type ActionError = ReturnType<typeof actionError>

/**
 * Envío de una acción de mantenimiento: un solo envío a la vez (saving
 * deshabilita los botones) y el error clasificado (409 de versión -> "Recargar";
 * 409 por documentos y 400 -> mensaje del servidor). Nunca reintenta solo.
 */
export function useMaintenanceAction() {
  const saving = ref(false)
  const error = ref<ActionError | null>(null)

  async function run<T>(request: () => Promise<T>): Promise<{ ok: true; value: T } | { ok: false }> {
    if (saving.value) return { ok: false }
    saving.value = true
    error.value = null
    try {
      return { ok: true, value: await request() }
    } catch (err) {
      error.value = err instanceof ApiError
        ? actionError(err.status, err.message)
        : { kind: 'error', message: 'No se pudo completar la acción. Revisa tu conexión e intenta de nuevo.' }
      return { ok: false }
    } finally {
      saving.value = false
    }
  }

  function fail(message: string) {
    error.value = { kind: 'error', message }
  }

  function reset() {
    error.value = null
  }

  return { saving, error, run, fail, reset }
}

// Tipos de mantenimiento (catálogo): se piden una vez por sesión de la página.
let typesRequest: Promise<CatalogOption[]> | null = null

export function loadMaintenanceTypes(): Promise<CatalogOption[]> {
  typesRequest ??= maintenanceApi
    .catalogs()
    .then((c) => c.maintenanceTypes)
    .catch(() => {
      typesRequest = null
      return []
    })
  return typesRequest
}
