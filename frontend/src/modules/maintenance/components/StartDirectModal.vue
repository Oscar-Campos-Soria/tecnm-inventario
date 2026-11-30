<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { maintenanceApi } from '../api'
import { LIMITS, validateStartDirect } from '../logic'
import type { CatalogOption } from '../logic'
import { loadMaintenanceTypes, useMaintenanceAction } from '../useMaintenanceAction'
import AssetPicker from './AssetPicker.vue'
import type { PickedAsset } from './AssetPicker.vue'
import ConflictBanner from './ConflictBanner.vue'
import IncidentSelect from './IncidentSelect.vue'
import TechnicianSelect from './TechnicianSelect.vue'

// Iniciar ahora, sin programar (POST /api/maintenance/start): queda EN_CURSO y el
// activo pasa a EN_MANTENIMIENTO. Incidente opcional: solo abiertos del equipo elegido.
// fixedAsset: desde la ficha del activo el equipo ya está elegido (sin buscador).
const props = withDefaults(defineProps<{ open: boolean; fixedAsset?: PickedAsset | null }>(), { fixedAsset: null })
const emit = defineEmits<{ close: []; created: [id: number, assetStatusCode: string] }>()

const ids = { type: useId(), description: useId() }
const types = ref<CatalogOption[]>([])
const asset = ref<PickedAsset | null>(null)
const form = ref({ typeId: '', performedBy: null as number | null, description: '', incidentId: null as number | null })
const { saving, error, run, fail, reset } = useMaintenanceAction()

watch(
  () => props.open,
  (open) => {
    if (!open) return
    asset.value = props.fixedAsset
    form.value = { typeId: '', performedBy: null, description: '', incidentId: null }
    reset()
    loadMaintenanceTypes().then((list) => (types.value = list))
  },
)

async function submit() {
  const f = form.value
  const result = validateStartDirect({
    assetId: asset.value?.assetId ?? null,
    maintenanceTypeId: f.typeId ? Number(f.typeId) : null,
    performedBy: f.performedBy,
    description: f.description,
    incidentId: f.incidentId,
  })
  if (!result.ok) return fail(result.error)
  const sent = await run(() => maintenanceApi.startDirect(result.value))
  if (sent.ok) emit('created', sent.value.maintenanceRecordId, sent.value.assetStatusCode)
}

function close() {
  if (!saving.value) emit('close')
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiModal :open="open" title="Iniciar mantenimiento ahora" @close="close">
    <form novalidate class="space-y-3" @submit.prevent="submit">
      <p class="text-sm text-muted-foreground">El equipo queda "En mantenimiento" hasta que lo completes o lo canceles.</p>
      <p v-if="fixedAsset" class="text-sm text-foreground">Equipo: <span class="font-medium">{{ fixedAsset.inventoryCode }}</span></p>
      <AssetPicker v-else v-model="asset" />
      <div>
        <label :for="ids.type" class="mb-1 block text-sm font-medium text-foreground">Tipo</label>
        <select :id="ids.type" v-model="form.typeId" :class="[field, 'cursor-pointer px-2.5']">
          <option value="" disabled>Elige…</option>
          <option v-for="type in types" :key="type.id" :value="String(type.id)">{{ type.name }}</option>
        </select>
      </div>
      <TechnicianSelect v-model="form.performedBy" empty-label="Yo (quien lo inicia)" />
      <IncidentSelect v-model="form.incidentId" :asset-id="asset?.assetId ?? null" />
      <div>
        <label :for="ids.description" class="mb-1 block text-sm font-medium text-foreground">Qué se va a hacer (opcional)</label>
        <textarea :id="ids.description" v-model="form.description" rows="3" :maxlength="LIMITS.textLength" class="w-full rounded-md border border-border bg-background px-3 py-2 text-sm text-foreground" />
      </div>
      <ConflictBanner :error="error" />
      <div class="flex justify-end gap-2">
        <UiButton :disabled="saving" @click="close">Cancelar</UiButton>
        <UiButton type="submit" variant="primary" :disabled="saving">{{ saving ? 'Iniciando…' : 'Iniciar' }}</UiButton>
      </div>
    </form>
  </UiModal>
</template>
