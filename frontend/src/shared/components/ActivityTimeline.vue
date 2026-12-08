<script setup lang="ts">
import { formatDateTime } from '../utils/format'
import type { ActivityEvent } from '../utils/activity'

// Línea de tiempo de un incidente o ticket. owner = tabla propia; lo demás llega por relación (mantenimiento, ticket ligado).
const props = defineProps<{
  events: ActivityEvent[] | null
  error?: string
  owner: 'incidents' | 'tickets'
  statusLabel: (code: string) => string
}>()

const RELATED: Record<string, string> = {
  maintenance_records: 'Se registró un mantenimiento',
  tickets: 'Se ligó un ticket de la mesa de ayuda',
  inventory_records: 'Se registró en un levantamiento físico',
}

function title(e: ActivityEvent): string {
  if (e.source !== props.owner) return RELATED[e.source] ?? 'Cambio relacionado'
  if (e.action === 'INSERT') return props.owner === 'incidents' ? 'Se reportó el incidente' : 'Se levantó el ticket'
  if (e.action === 'DELETE') return 'Se eliminó'
  if (e.assignedTo) return `Se asignó a ${e.assignedTo}`
  if (e.status) return props.statusLabel(e.status)
  if (e.priority) return `Prioridad cambiada a ${e.priority.toLowerCase()}`
  return 'Se actualizaron los datos'
}

// Estado nuevo junto a una asignación, para no perderlo cuando el título habla de la asignación.
function extra(e: ActivityEvent): string | null {
  if (e.source !== props.owner) return null
  if ((e.action === 'INSERT' || e.assignedTo) && e.status) return `Estado: ${props.statusLabel(e.status)}`
  return null
}

function dotClass(e: ActivityEvent): string {
  if (e.source !== props.owner) return 'bg-secondary'
  if (e.status === 'RESUELTO' || e.status === 'CERRADO') return 'bg-state-available'
  if (e.action === 'INSERT') return 'bg-state-fault'
  if (e.assignedTo) return 'bg-state-assigned'
  return 'bg-state-maintenance'
}
</script>

<template>
  <section aria-labelledby="linea-tiempo" class="rounded-lg border border-border bg-card p-5">
    <h2 id="linea-tiempo" class="mb-4 font-display text-base font-semibold text-foreground">Línea de tiempo</h2>
    <p v-if="error" role="alert" class="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ error }}</p>
    <p v-else-if="events === null" class="text-sm text-muted-foreground">Cargando…</p>
    <p v-else-if="events.length === 0" class="text-sm text-muted-foreground">Sin movimientos registrados.</p>
    <ol v-else class="relative space-y-4 border-l border-border pl-5">
      <li v-for="e in events" :key="e.id" class="relative">
        <span :class="['absolute -left-[1.6rem] top-1.5 h-2.5 w-2.5 rounded-full ring-4 ring-card', dotClass(e)]" aria-hidden="true" />
        <p class="text-sm font-medium text-foreground">{{ title(e) }}</p>
        <p class="text-xs text-muted-foreground">
          <time :datetime="e.at">{{ formatDateTime(e.at) }}</time>
          <template v-if="e.performedBy">, por {{ e.performedBy }}</template>
        </p>
        <p v-if="extra(e)" class="mt-0.5 text-sm text-secondary">{{ extra(e) }}</p>
        <p v-if="e.note" class="mt-1 whitespace-pre-wrap rounded-md bg-muted px-3 py-2 text-sm text-foreground">{{ e.note }}</p>
      </li>
    </ol>
  </section>
</template>
