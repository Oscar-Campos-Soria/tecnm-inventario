<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { todayIso } from '../../../shared/utils/format'
import { maintenanceApi } from '../api'
import { LIMITS, MESSAGES, validateSchedule } from '../logic'
import type { CatalogOption } from '../logic'
import { loadMaintenanceTypes, useMaintenanceAction } from '../useMaintenanceAction'
import AssetPicker from './AssetPicker.vue'
import type { PickedAsset } from './AssetPicker.vue'
import ConflictBanner from './ConflictBanner.vue'
import TechnicianSelect from './TechnicianSelect.vue'

// Programar (POST /api/maintenance): queda PROGRAMADO. Solo fecha, a mediodía local;
// una fecha pasada no se bloquea (el backend la acepta), solo se avisa.
// fixedAsset: desde la ficha del activo el equipo ya está elegido (sin buscador).
const props = withDefaults(defineProps<{ open: boolean; fixedAsset?: PickedAsset | null }>(), { fixedAsset: null })
const emit = defineEmits<{ close: []; created: [id: number] }>()

const ids = { type: useId(), date: useId(), description: useId() }
const types = ref<CatalogOption[]>([])
const asset = ref<PickedAsset | null>(null)
const form = ref({ typeId: '', date: '', performedBy: null as number | null, description: '' })
const { saving, error, run, fail, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    asset.value = props.fixedAsset
    form.value = { typeId: '', date: '', performedBy: null, description: '' }
    reset()
    loadMaintenanceTypes().then((list) => (types.value = list))
  },
)

const today = todayIso()
const pastDate = computed(() => !!form.value.date && form.value.date < today)

async function submit() {
  const f = form.value
  const result = validateSchedule(
    { assetId: asset.value?.assetId ?? null, maintenanceTypeId: f.typeId ? Number(f.typeId) : null, date: f.date, performedBy: f.performedBy, description: f.description },
    today,
  )
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.create(result.value))
  if (sent.ok) emit('created', sent.value.maintenanceRecordId)
}

function close() {
  if (!saving.value) emit('close')
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiModal :open="open" title="Programar mantenimiento" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <p v-if="fixedAsset" class="text-sm text-foreground">Equipo: <span class="font-medium">{{ fixedAsset.inventoryCode }}</span></p>
      <AssetPicker v-else v-model="asset" />
      <div class="grid gap-3 sm:grid-cols-2">
        <div>
          <label :for="ids.type" class="mb-1 block text-sm font-medium text-foreground">Tipo</label>
          <select :id="ids.type" v-model="form.typeId" :class="[field, 'cursor-pointer px-2.5']">
            <option value="" disabled>Elige…</option>
            <option v-for="type in types" :key="type.id" :value="String(type.id)">{{ type.name }}</option>
          </select>
        </div>
        <div>
          <label :for="ids.date" class="mb-1 block text-sm font-medium text-foreground">Fecha programada</label>
          <input :id="ids.date" v-model="form.date" type="date" :class="field" />
        </div>
      </div>
      <p v-if="pastDate" role="status" class="rounded-md bg-warning/10 px-3 py-2 text-sm text-foreground">{{ MESSAGES.pastDate }}</p>
      <TechnicianSelect v-model="form.performedBy" />
      <div>
        <label :for="ids.description" class="mb-1 block text-sm font-medium text-foreground">Qué se va a hacer (opcional)</label>
        <textarea :id="ids.description" v-model="form.description" rows="3" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
      </div>
      <ConflictBanner :error="error" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Guardando…' : 'Programar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
