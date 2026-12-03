<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import { todayIso } from '../../../shared/utils/format'
import { maintenanceApi } from '../api'
import { LIMITS, canResolveIncident, completeFormFrom, releaseMessage, validateComplete } from '../logic'
import type { CompleteForm } from '../logic'
import type { MaintenanceDetail } from '../types'
import { useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'

// Completar un EN_CURSO (POST /{id}/complete). La fecha de cierre la pone el servidor.
// Descripción y piezas vienen precargadas: vacías conservan lo guardado.
const props = defineProps<{ open: boolean; detail: MaintenanceDetail }>()
// Resolver el incidente exige incidents.resolve (rol o delegación), no solo maintenance.manage.
const { hasPermission } = useAuth()
const emit = defineEmits<{ close: []; done: [notice: string]; reload: [] }>()

const ids = { description: useId(), parts: useId(), cost: useId(), next: useId(), resolve: useId(), solution: useId() }
const form = ref<CompleteForm>({ description: '', partsUsed: '', cost: '', nextDate: '' })
const { saving, error, run, fail, reset } = useMaintenanceAction()
const today = todayIso()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    form.value = completeFormFrom(props.detail)
    reset()
  },
)

async function submit() {
  const result = validateComplete(props.detail.version, form.value, todayIso())
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.complete(props.detail.maintenanceRecordId, result.value))
  if (!sent.ok) return
  const incident = sent.value.resolvedIncidentId ? ` Incidente #${sent.value.resolvedIncidentId} resuelto.` : ''
  emit('done', `Mantenimiento completado.${incident} ${releaseMessage(sent.value)}`)
}

function close() {
  if (!saving.value) emit('close')
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiModal :open="open" :title="`Completar mantenimiento de ${detail.assetInventoryCode}`" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <div>
        <label :for="ids.description" class="mb-1 block text-sm font-medium text-foreground">Qué se hizo</label>
        <textarea :id="ids.description" v-model="form.description" rows="3" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
      </div>
      <div>
        <label :for="ids.parts" class="mb-1 block text-sm font-medium text-foreground">Piezas usadas (opcional)</label>
        <input :id="ids.parts" v-model="form.partsUsed" type="text" :maxlength="LIMITS.textLength" :class="field" />
      </div>
      <div class="grid gap-3 sm:grid-cols-2">
        <div>
          <label :for="ids.cost" class="mb-1 block text-sm font-medium text-foreground">Costo MXN (opcional)</label>
          <input :id="ids.cost" v-model="form.cost" type="text" inputmode="decimal" placeholder="0.00" :class="field" />
        </div>
        <div>
          <label :for="ids.next" class="mb-1 block text-sm font-medium text-foreground">Próximo mantenimiento (opcional)</label>
          <input :id="ids.next" v-model="form.nextDate" type="date" :min="today" :class="field" />
        </div>
      </div>
      <div v-if="canResolveIncident(detail, hasPermission) && detail.incident" class="rounded-md border border-border p-3">
        <label :for="ids.resolve" class="flex min-h-[44px] cursor-pointer items-center gap-2 text-sm font-medium text-foreground">
          <input :id="ids.resolve" v-model="form.resolveIncident" type="checkbox" class="h-4 w-4" />
          Resolver también el incidente #{{ detail.incident.id }} ({{ detail.incident.title }})
        </label>
        <div v-if="form.resolveIncident" class="mt-2">
          <label :for="ids.solution" class="mb-1 block text-sm font-medium text-foreground">Solución del incidente</label>
          <textarea :id="ids.solution" v-model="form.incidentSolution" rows="2" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
        </div>
      </div>
      <ConflictBanner :error="error" @reload="emit('reload')" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Guardando…' : 'Completar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
