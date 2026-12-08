<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiError } from '../../../shared/api/http'
import UiButton from '../../../shared/components/UiButton.vue'
import { assistantApi } from '../api'
import type { IncidentDraft } from '../types'
import AssetTag from '../../../shared/components/AssetTag.vue'

// Borrador de incidente que armó el asistente (etapa 4). Solo este clic lo crea, con el mismo
// POST /api/incidents de la pantalla Incidentes: el modelo nunca escribe.
const props = defineProps<{ draft: IncidentDraft }>()

const state = ref<'draft' | 'sending' | 'created' | 'discarded'>('draft')
const incidentId = ref<number | null>(null)
const error = ref('')

async function create() {
  if (state.value !== 'draft') return
  state.value = 'sending'
  error.value = ''
  try {
    incidentId.value = (await assistantApi.createIncident(props.draft)).incidentId
    state.value = 'created'
  } catch (e) {
    error.value = e instanceof ApiError ? e.message : 'No se pudo reportar el incidente. Intenta de nuevo.'
    state.value = 'draft'
  }
}
</script>

<template>
  <div class="mt-3 rounded-lg border border-border bg-background p-3" role="group" aria-label="Borrador de incidente">
    <p class="text-xs font-semibold text-muted-foreground">Borrador de incidente</p>
    <dl class="mt-2 space-y-1 text-sm">
      <div><dt class="inline text-muted-foreground">Equipo: </dt><dd class="inline"><AssetTag :code="draft.equipo" /></dd></div>
      <div><dt class="inline text-muted-foreground">Tipo: </dt><dd class="inline">{{ draft.tipo }}</dd></div>
      <div><dt class="inline text-muted-foreground">Prioridad: </dt><dd class="inline">{{ draft.prioridad }}</dd></div>
      <div><dt class="inline text-muted-foreground">Qué falla: </dt><dd class="inline font-medium">{{ draft.titulo }}</dd></div>
      <div v-if="draft.descripcion"><dt class="inline text-muted-foreground">Detalles: </dt><dd class="inline whitespace-pre-wrap">{{ draft.descripcion }}</dd></div>
    </dl>

    <p v-if="state === 'draft' || state === 'sending'" class="mt-2 rounded-md bg-warning/10 px-3 py-2 text-sm text-foreground">
      Al reportarlo, el equipo {{ draft.equipo }} quedará <strong>con falla</strong> hasta que se resuelva.
    </p>
    <p v-if="error" role="alert" class="mt-2 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ error }}</p>

    <p v-if="state === 'created'" role="status" class="mt-3 text-sm text-foreground">
      Incidente reportado.
      <RouterLink :to="{ name: 'incident-detail', params: { incidentId: incidentId } }" class="font-semibold text-primary underline">
        Ver incidente #{{ incidentId }}
      </RouterLink>
    </p>
    <p v-else-if="state === 'discarded'" class="mt-3 text-sm text-muted-foreground">Borrador descartado. No se creó nada.</p>
    <div v-else class="mt-3 flex flex-wrap gap-2">
      <UiButton variant="primary" :disabled="state === 'sending'" @click="create">
        {{ state === 'sending' ? 'Reportando…' : 'Reportar incidente' }}
      </UiButton>
      <UiButton :disabled="state === 'sending'" @click="state = 'discarded'">Descartar</UiButton>
    </div>
    <p v-if="state === 'draft'" class="mt-2 text-xs text-muted-foreground">¿Algo no cuadra? Pídele a Tecsito que lo cambie.</p>
  </div>
</template>
