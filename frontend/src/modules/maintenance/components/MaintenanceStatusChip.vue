<script setup lang="ts">
import { computed } from 'vue'
import { MAINTENANCE_STATUS_LABELS } from '../logic'
import type { MaintenanceStatus } from '../types'

// Chip de estado del mantenimiento: azul = programado, ámbar = en curso
// (el activo está fuera de circulación), verde = completado, gris = cancelado.
const props = defineProps<{ status: MaintenanceStatus }>()

const CHIP: Record<MaintenanceStatus, string> = {
  PROGRAMADO: 'chip-info',
  EN_CURSO: 'chip-warning',
  COMPLETADO: 'chip-success',
  CANCELADO: 'chip-neutral',
}

const chipClass = computed(() => CHIP[props.status] ?? 'chip-neutral')
</script>

<template>
  <span :class="['chip', chipClass]">{{ MAINTENANCE_STATUS_LABELS[status] ?? status }}</span>
</template>
