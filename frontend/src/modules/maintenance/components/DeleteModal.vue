<script setup lang="ts">
import { watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { maintenanceApi } from '../api'
import type { MaintenanceDetail } from '../types'
import { useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'

// Borrar (DELETE /{id}?expectedVersion, maintenance.delete): borrado lógico, solo
// para registros capturados por error. Con documentos -> 409 tal cual, sin "Recargar".
const props = defineProps<{ open: boolean; detail: MaintenanceDetail }>()
const emit = defineEmits<{ close: []; deleted: []; reload: [] }>()

const { saving, error, run, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => open && reset(),
)

async function submit() {
  const sent = await run(() => maintenanceApi.remove(props.detail.maintenanceRecordId, props.detail.version))
  if (sent.ok) emit('deleted')
}

function close() {
  if (!saving.value) emit('close')
}
</script>

<template>
  <UiModal :open="open" title="Eliminar mantenimiento" @close="close">
    <div class="space-y-3">
      <p class="text-sm text-foreground">
        ¿Eliminar el mantenimiento #{{ detail.maintenanceRecordId }} de {{ detail.assetInventoryCode }}?
        Úsalo solo si se capturó por error: dejará de aparecer en listas y calendario.
      </p>
      <ConflictBanner :error="error" @reload="emit('reload')" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Volver</UiButton>
        <UiButton variant="danger" :disabled="saving" @click="submit">{{ saving ? 'Eliminando…' : 'Eliminar' }}</UiButton>
      </div>
    </div>
  </UiModal>
</template>
