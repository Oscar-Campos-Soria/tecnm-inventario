<script setup lang="ts">
import { ref, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { maintenanceApi } from '../api'
import { buildStartBody, startMessage } from '../logic'
import type { MaintenanceDetail } from '../types'
import { useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'
import IncidentSelect from './IncidentSelect.vue'

// Iniciar un PROGRAMADO (POST /{id}/start): pasa a EN_CURSO y el activo a EN_MANTENIMIENTO.
const props = defineProps<{ open: boolean; detail: MaintenanceDetail }>()
const emit = defineEmits<{ close: []; done: [notice: string]; reload: [] }>()

const incidentId = ref<number | null>(null)
const { saving, error, run, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    incidentId.value = props.detail.incidentId
    reset()
  },
)

async function submit() {
  const sent = await run(() => maintenanceApi.start(props.detail.maintenanceRecordId, buildStartBody(props.detail.version, incidentId.value)))
  if (sent.ok) emit('done', startMessage(sent.value.assetStatusCode))
}

function close() {
  if (!saving.value) emit('close')
}
</script>

<template>
  <UiModal :open="open" title="Iniciar mantenimiento" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <p class="text-sm text-muted-foreground">
        El equipo {{ detail.assetInventoryCode }} quedará "En mantenimiento" hasta que lo completes o lo canceles.
      </p>
      <IncidentSelect v-model="incidentId" :asset-id="detail.assetId" />
      <ConflictBanner :error="error" @reload="emit('reload')" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Iniciando…' : 'Iniciar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
