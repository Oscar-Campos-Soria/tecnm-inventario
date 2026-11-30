<script setup lang="ts">
import { onMounted, ref, useId } from 'vue'
import { maintenanceApi } from '../api'
import type { MaintenanceTechnician } from '../types'

// Técnico opcional (GET /api/maintenance/technicians, maintenance.manage).
// Vacío = sin técnico (o, al iniciar, quien lo inicia: lo decide el backend).
const model = defineModel<number | null>({ required: true })
const props = defineProps<{ label?: string; emptyLabel?: string }>()

const selectId = useId()
const technicians = ref<MaintenanceTechnician[]>([])
const loadError = ref(false)

onMounted(() => {
  maintenanceApi
    .technicians()
    .then((list) => (technicians.value = list))
    .catch(() => (loadError.value = true))
})

function onChange(value: string) {
  model.value = value ? Number(value) : null
}
</script>

<template>
  <div>
    <label :for="selectId" class="mb-1 block text-sm font-medium text-foreground">{{ props.label ?? 'Técnico (opcional)' }}</label>
    <select
      :id="selectId"
      :value="model === null ? '' : String(model)"
      class="min-h-[44px] w-full cursor-pointer rounded-md border border-border bg-background px-2.5 text-sm text-foreground"
      @change="onChange(($event.target as HTMLSelectElement).value)"
    >
      <option value="">{{ props.emptyLabel ?? 'Sin técnico' }}</option>
      <option v-for="tech in technicians" :key="tech.id" :value="String(tech.id)">{{ tech.fullName }}</option>
    </select>
    <p v-if="loadError" class="mt-1 text-xs text-muted-foreground">No se pudo cargar la lista de técnicos.</p>
  </div>
</template>
