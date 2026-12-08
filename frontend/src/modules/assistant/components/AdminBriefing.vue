<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError } from '../../../shared/api/http'
import UiButton from '../../../shared/components/UiButton.vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import { formatRelative } from '../../../shared/utils/format'
import { ticketsApi } from '../../tickets/api'
import type { Briefing } from '../types'

// Saludo proactivo de Tecsito para quien atiende tickets: cuántos hay sin asignar y los más recientes.
const props = defineProps<{ briefing: Briefing }>()
const emit = defineEmits<{ assigned: [] }>()

const { session } = useAuth()
const busy = ref<number | null>(null)
const error = ref('')

async function assignToMe(ticketId: number, version: number) {
  if (!session.value || busy.value !== null) return
  busy.value = ticketId
  error.value = ''
  try {
    await ticketsApi.assign(ticketId, version, session.value.userId)
    emit('assigned')
  } catch (e) {
    error.value = e instanceof ApiError ? e.message : 'No pude asignártelo. Intenta de nuevo.'
  } finally {
    busy.value = null
  }
}
</script>

<template>
  <div class="text-sm text-foreground">
    <p v-if="props.briefing.unassigned === 0">¡Hola! No tienes tickets nuevos sin asignar. Todo al corriente.</p>
    <template v-else>
      <p>
        ¡Hola! Tienes <strong>{{ props.briefing.unassigned }}</strong>
        {{ props.briefing.unassigned === 1 ? 'ticket nuevo sin asignar' : 'tickets nuevos sin asignar' }}
        ({{ props.briefing.fromTecsito }} {{ props.briefing.fromTecsito === 1 ? 'creado' : 'creados' }} con Tecsito).
      </p>
      <p v-if="error" role="alert" class="mt-2 rounded-md bg-destructive/10 px-3 py-2 text-destructive-ink">{{ error }}</p>
      <ul class="mt-2 space-y-2">
        <li
          v-for="(t, i) in props.briefing.latest"
          :key="t.ticketId"
          class="tecsito-stagger rounded-lg border border-border bg-background p-3"
          :style="{ '--i': i }"
        >
          <p class="font-medium">{{ t.title }}</p>
          <p class="text-xs text-muted-foreground">
            {{ t.requesterName }} · {{ formatRelative(t.createdAt) }}
            <span v-if="t.fromTecsito" class="chip chip-info ml-1">Tecsito</span>
          </p>
          <div class="mt-2 flex flex-wrap gap-2">
            <RouterLink
              :to="{ name: 'ticket-detail', params: { ticketId: t.ticketId } }"
              class="inline-flex min-h-[44px] items-center rounded-lg border border-border bg-card px-4 text-sm text-primary hover:border-accent hover:bg-muted"
            >
              Ver ticket
            </RouterLink>
            <UiButton variant="primary" :disabled="busy !== null" @click="assignToMe(t.ticketId, t.version)">
              {{ busy === t.ticketId ? 'Asignando…' : 'Asignármelo' }}
            </UiButton>
          </div>
        </li>
      </ul>
    </template>
  </div>
</template>

<style scoped>
/* Aparecen uno tras otro (--i). Sin movimiento si la persona lo pidió. */
@media (prefers-reduced-motion: no-preference) {
  .tecsito-stagger {
    animation: tecsito-in 280ms ease-out both;
    animation-delay: calc(var(--i, 0) * 90ms);
  }
}

@keyframes tecsito-in {
  from {
    opacity: 0;
    transform: translateY(6px);
  }
}
</style>
