<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { todayIso } from '../../../shared/utils/format'
import { maintenanceApi } from '../api'
import { LIMITS, validateRecord } from '../logic'
import type { CatalogOption, RecordForm } from '../logic'
import { loadMaintenanceTypes, useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'
import IncidentSelect from './IncidentSelect.vue'
import TechnicianSelect from './TechnicianSelect.vue'

// Registrar un mantenimiento YA realizado (POST /api/maintenance/record): nace
// COMPLETADO y no cambia el estado del activo ni el incidente (solo lo vincula).
// Hoy = instante actual; fecha pasada = mediodía local (validateRecord).
const props = defineProps<{ open: boolean; assetId: number; inventoryCode: string }>()
const emit = defineEmits<{ close: []; created: [id: number] }>()

const ids = { type: useId(), date: useId(), start: useId(), description: useId(), parts: useId(), cost: useId(), next: useId() }
const types = ref<CatalogOption[]>([])
const today = ref(todayIso())

function emptyForm(): RecordForm {
  return {
    assetId: props.assetId,
    maintenanceTypeId: null,
    date: todayIso(),
    startDate: '',
    description: '',
    partsUsed: '',
    cost: '',
    nextDate: '',
    performedBy: null,
    incidentId: null,
  }
}

const form = ref<RecordForm>(emptyForm())
const { saving, error, run, fail, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    today.value = todayIso()
    form.value = emptyForm()
    reset()
    loadMaintenanceTypes().then((list) => (types.value = list))
  },
)

async function submit() {
  const result = validateRecord(form.value, todayIso(), new Date())
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.record(result.value))
  if (sent.ok) emit('created', sent.value.maintenanceRecordId)
}

function close() {
  if (!saving.value) emit('close')
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiModal :open="open" :title="`Registrar mantenimiento realizado en ${inventoryCode}`" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <p class="text-sm text-muted-foreground">Para algo que ya se hizo. No cambia el estado del equipo.</p>
      <div class="grid gap-3 sm:grid-cols-2">
        <div>
          <label :for="ids.type" class="mb-1 block text-sm font-medium text-foreground">Tipo</label>
          <select
            :id="ids.type"
            :value="form.maintenanceTypeId === null ? '' : String(form.maintenanceTypeId)"
            :class="[field, 'cursor-pointer px-2.5']"
            @change="form.maintenanceTypeId = ($event.target as HTMLSelectElement).value ? Number(($event.target as HTMLSelectElement).value) : null"
          >
            <option value="" disabled>Elige…</option>
            <option v-for="type in types" :key="type.id" :value="String(type.id)">{{ type.name }}</option>
          </select>
        </div>
        <div>
          <label :for="ids.date" class="mb-1 block text-sm font-medium text-foreground">Fecha en que se hizo</label>
          <input :id="ids.date" v-model="form.date" type="date" :max="today" :class="field" />
        </div>
        <div>
          <label :for="ids.start" class="mb-1 block text-sm font-medium text-foreground">Inicio (opcional)</label>
          <input :id="ids.start" v-model="form.startDate" type="date" :max="form.date || today" :class="field" />
        </div>
        <div>
          <label :for="ids.next" class="mb-1 block text-sm font-medium text-foreground">Próximo mantenimiento (opcional)</label>
          <input :id="ids.next" v-model="form.nextDate" type="date" :min="form.date || today" :class="field" />
        </div>
      </div>
      <div>
        <label :for="ids.description" class="mb-1 block text-sm font-medium text-foreground">Qué se hizo</label>
        <textarea :id="ids.description" v-model="form.description" rows="3" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
      </div>
      <div class="grid gap-3 sm:grid-cols-2">
        <div>
          <label :for="ids.parts" class="mb-1 block text-sm font-medium text-foreground">Piezas usadas (opcional)</label>
          <input :id="ids.parts" v-model="form.partsUsed" type="text" :maxlength="LIMITS.textLength" :class="field" />
        </div>
        <div>
          <label :for="ids.cost" class="mb-1 block text-sm font-medium text-foreground">Costo MXN (opcional)</label>
          <input :id="ids.cost" v-model="form.cost" type="text" inputmode="decimal" placeholder="0.00" :class="field" />
        </div>
      </div>
      <TechnicianSelect v-model="form.performedBy" empty-label="Yo (quien lo registra)" />
      <IncidentSelect v-model="form.incidentId" :asset-id="assetId" any-status />
      <ConflictBanner :error="error" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Guardando…' : 'Registrar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
