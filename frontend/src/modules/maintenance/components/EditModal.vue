<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { todayIso } from '../../../shared/utils/format'
import { maintenanceApi } from '../api'
import { LIMITS, MESSAGES, buildUpdateBody, clearedWarning, editFormFrom } from '../logic'
import type { CatalogOption, EditForm } from '../logic'
import type { MaintenanceDetail } from '../types'
import { loadMaintenanceTypes, useMaintenanceAction } from '../useMaintenanceAction'
import ConflictBanner from './ConflictBanner.vue'
import TechnicianSelect from './TechnicianSelect.vue'

// Editar (PUT /{id}) con el estado COMPLETO de los editables (buildUpdateBody).
// PROGRAMADO: fecha, tipo, técnico y descripción. EN_CURSO: solo técnico y descripción.
const props = defineProps<{ open: boolean; detail: MaintenanceDetail }>()
const emit = defineEmits<{ close: []; done: [notice: string]; reload: [] }>()

const ids = { type: useId(), date: useId(), description: useId() }
const types = ref<CatalogOption[]>([])
const form = ref<EditForm>({ date: '', maintenanceTypeId: null, performedBy: null, description: '' })
const { saving, error, run, fail, reset } = useMaintenanceAction()
const isScheduled = computed(() => props.detail.status === 'PROGRAMADO')

watch(
  () => props.open,
  async (open) => {
    if (!open) return
    reset()
    types.value = await loadMaintenanceTypes()
    form.value = editFormFrom(props.detail, types.value)
  },
)

const preview = computed(() => buildUpdateBody(props.detail, form.value))
const warning = computed(() => (preview.value.ok ? clearedWarning(preview.value.cleared) : null))
const pastDate = computed(() => isScheduled.value && !!form.value.date && form.value.date < todayIso())

async function submit() {
  const result = buildUpdateBody(props.detail, form.value)
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.update(props.detail.maintenanceRecordId, result.value))
  if (sent.ok) emit('done', 'Cambios guardados.')
}

function close() {
  if (!saving.value) emit('close')
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiModal :open="open" title="Editar mantenimiento" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <div v-if="isScheduled" class="grid gap-3 sm:grid-cols-2">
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
          <label :for="ids.date" class="mb-1 block text-sm font-medium text-foreground">Fecha programada</label>
          <input :id="ids.date" v-model="form.date" type="date" :class="field" />
        </div>
      </div>
      <p v-else class="text-sm text-muted-foreground">En curso: solo se pueden cambiar el técnico y la descripción.</p>
      <p v-if="pastDate" role="status" class="rounded-md bg-warning/10 px-3 py-2 text-sm text-foreground">{{ MESSAGES.pastDate }}</p>
      <TechnicianSelect v-model="form.performedBy" />
      <div>
        <label :for="ids.description" class="mb-1 block text-sm font-medium text-foreground">Descripción</label>
        <textarea :id="ids.description" v-model="form.description" rows="3" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
      </div>
      <p v-if="warning" role="status" class="rounded-md bg-warning/10 px-3 py-2 text-sm text-foreground">{{ warning }}</p>
      <ConflictBanner :error="error" @reload="emit('reload')" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Guardando…' : 'Guardar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
