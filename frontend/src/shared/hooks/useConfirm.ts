import { shallowRef } from 'vue'

// Confirmación con UiModal en lugar de window.confirm (accesible, con el estilo de la app).
// Un solo diálogo a la vez, montado una vez en App.vue (UiConfirmHost).
export interface PendingConfirm {
  message: string
  confirmLabel: string
  danger: boolean
  resolve: (ok: boolean) => void
}

export const pendingConfirm = shallowRef<PendingConfirm | null>(null)

/** Resuelve true si la persona confirma; false si cancela, cierra o abre otra confirmación. */
export function confirmDialog(
  message: string,
  options: { confirmLabel?: string; danger?: boolean } = {},
): Promise<boolean> {
  pendingConfirm.value?.resolve(false)
  return new Promise((resolve) => {
    pendingConfirm.value = {
      message,
      confirmLabel: options.confirmLabel ?? 'Confirmar',
      danger: options.danger ?? false,
      resolve,
    }
  })
}

export function answerConfirm(ok: boolean): void {
  const pending = pendingConfirm.value
  pendingConfirm.value = null
  pending?.resolve(ok)
}
