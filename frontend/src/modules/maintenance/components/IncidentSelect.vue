<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import { maintenanceApi } from '../api'
import { allIncidentOptions, openIncidentOptions } from '../logic'

// Incidente opcional para ligar. Al iniciar: solo los ABIERTOS del activo
// (anyStatus=false). Al registrar algo ya hecho: cualquier estado (anyStatus).
// Sin incidents.view no se ofrece (GET /api/incidents lo exige).
const model = defineModel<number | null>({ required: true })
const props = withDefaults(defineProps<{ assetId: number | null; anyStatus?: boolean }>(), { anyStatus: false })

const { hasPermission } = useAuth()
const canView = computed(() => hasPermission('incidents.view'))
const selectId = useId()
const options = ref<{ id: number; label: string }[]>([])

let requestId = 0
watch(
  () => props.assetId,
  (assetId) => {
    model.value = null
    options.value = []
    if (assetId === null || !canView.value) return
    const current = ++requestId
    maintenanceApi
      .incidents(assetId, !props.anyStatus)
      .then((items) => current === requestId && (options.value = props.anyStatus ? allIncidentOptions(items) : openIncidentOptions(items)))
      .catch(() => current === requestId && (options.value = []))
  },
  { immediate: true },
)
</script>

<template>
  <div v-if="canView && assetId !== null">
    <label :for="selectId" class="mb-1 block text-sm font-medium text-foreground">{{ anyStatus ? 'Incidente relacionado (opcional)' : 'Incidente que atiende (opcional)' }}</label>
    <select
      :id="selectId"
      :value="model === null ? '' : String(model)"
      :disabled="options.length === 0"
      class="min-h-[44px] w-full cursor-pointer rounded-md border border-border bg-background px-2.5 text-sm text-foreground disabled:cursor-not-allowed disabled:opacity-60"
      @change="model = ($event.target as HTMLSelectElement).value ? Number(($event.target as HTMLSelectElement).value) : null"
    >
      <option value="">{{ options.length === 0 ? (anyStatus ? 'El equipo no tiene incidentes' : 'El equipo no tiene incidentes abiertos') : 'Ninguno' }}</option>
      <option v-for="option in options" :key="option.id" :value="String(option.id)">{{ option.label }}</option>
    </select>
  </div>
</template>
