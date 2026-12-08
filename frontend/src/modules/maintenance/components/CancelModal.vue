<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { maintenanceApi } from '../api'
import { reasonCounter, releaseMessage, validateCancel } from '../logic'
import type { MaintenanceDetail } from '../types'
import { useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'

// Cancelar un PROGRAMADO o EN_CURSO (POST /{id}/cancel): motivo obligatorio, máx. 500.
const props = defineProps<{ open: boolean; detail: MaintenanceDetail }>()
const emit = defineEmits<{ close: []; done: [notice: string]; reload: [] }>()

const reasonId = useId()
const counterId = useId()
const reason = ref('')
const counter = computed(() => reasonCounter(reason.value))
const { saving, error, run, fail, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    reason.value = ''
    reset()
  },
)

async function submit() {
  const result = validateCancel(props.detail.version, reason.value)
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.cancel(props.detail.maintenanceRecordId, result.value))
  if (sent.ok) emit('done', `Mantenimiento cancelado. ${releaseMessage(sent.value)}`)
}

function close() {
  if (!saving.value) emit('close')
}
</script>

<template>
  <UiModal :open="open" title="Cancelar mantenimiento" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <p v-if="detail.status === 'EN_CURSO'" class="text-sm text-muted-foreground">
        Está en curso: al cancelarlo, el equipo vuelve al estado que le corresponda según sus incidentes y asignación.
      </p>
      <div>
        <label :for="reasonId" class="mb-1 block text-sm font-medium text-foreground">Motivo</label>
        <textarea
          :id="reasonId"
          v-model="reason"
          rows="3"
          :aria-describedby="counterId"
          :aria-invalid="counter.over"
          class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground"
        />
        <p :id="counterId" :class="['mt-1 text-right text-xs', counter.over ? 'font-semibold text-destructive-ink' : 'text-muted-foreground']">
          {{ counter.label }}
        </p>
      </div>
      <ConflictBanner :error="error" @reload="emit('reload')" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Volver</UiButton>
        <UiButton type="submit" variant="danger" :disabled="saving">{{ saving ? 'Cancelando…' : 'Cancelar mantenimiento' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
