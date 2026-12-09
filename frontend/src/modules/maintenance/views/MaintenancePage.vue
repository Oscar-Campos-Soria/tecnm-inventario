<script setup lang="ts">
import UiBasePage from '../../../shared/components/UiBasePage.vue'
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import UiButton from '../../../shared/components/UiButton.vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import MaintenanceCalendar from '../components/MaintenanceCalendar.vue'
import MaintenanceList from '../components/MaintenanceList.vue'
import ScheduleModal from '../components/ScheduleModal.vue'
import StartDirectModal from '../components/StartDirectModal.vue'
import { pageQuery, queryToFilters, readPageView, startMessage } from '../logic'
import type { MaintenanceTab, PageView, ScheduleWindow } from '../logic'
import type { MaintenanceFilters } from '../types'

// Mantenimiento (maintenance.view): calendario y lista, de solo lectura.
// La URL es la única fuente de verdad: pestaña, ventana del calendario y
// filtros de la lista se leen de route.query y cada cambio hace router.push,
// así "atrás", recargar y compartir el enlace conservan la vista.
const route = useRoute()
const router = useRouter()

const view = computed(() => readPageView(route.query))
const filters = computed(() => queryToFilters(route.query))

function go(nextView: PageView, nextFilters: MaintenanceFilters) {
  router.push({ path: '/maintenance', query: pageQuery(nextView, nextFilters) })
}

// Altas (maintenance.manage): al crear se navega al detalle nuevo con su aviso.
const { hasPermission } = useAuth()
const canManage = computed(() => hasPermission('maintenance.manage'))
const creating = ref<'schedule' | 'start' | null>(null)

function openDetail(id: number, notice: string) {
  creating.value = null
  router.push({ path: `/maintenance/${id}`, state: { notice } })
}

const tabs: { id: MaintenanceTab; label: string }[] = [
  { id: 'calendario', label: 'Calendario' },
  { id: 'lista', label: 'Lista' },
]
</script>

<template>
  <UiBasePage class="space-y-5">
    <header class="flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="font-display text-2xl font-semibold text-foreground">Mantenimiento</h1>
        <p class="mt-1 text-sm text-muted-foreground">Calendario de lo programado y bitácora de todos los mantenimientos. Abre uno para ver su detalle.</p>
      </div>
      <div v-if="canManage" class="flex flex-wrap gap-2">
        <UiButton @click="creating = 'start'">Iniciar ahora</UiButton>
        <UiButton variant="primary" @click="creating = 'schedule'">Programar mantenimiento</UiButton>
      </div>
    </header>

    <nav class="-mb-px flex gap-1 border-b border-border" aria-label="Vistas de mantenimiento">
      <button
        v-for="tab in tabs"
        :key="tab.id"
        type="button"
        :aria-current="view.tab === tab.id ? 'page' : undefined"
        :class="[
          'min-h-[44px] shrink-0 cursor-pointer border-b-2 px-3 text-sm transition-colors duration-150',
          view.tab === tab.id ? 'border-accent font-semibold text-primary' : 'border-transparent text-muted-foreground hover:text-primary',
        ]"
        @click="go({ ...view, tab: tab.id }, filters)"
      >
        {{ tab.label }}
      </button>
    </nav>

    <MaintenanceCalendar
      v-if="view.tab === 'calendario'"
      :days="view.days"
      @update:days="(days: ScheduleWindow) => go({ ...view, days }, filters)"
    />
    <MaintenanceList v-else :filters="filters" @change="(next: MaintenanceFilters) => go(view, next)" />

    <template v-if="canManage">
      <ScheduleModal
        :open="creating === 'schedule'"
        @close="creating = null"
        @created="(id: number) => openDetail(id, 'Mantenimiento programado.')"
      />
      <StartDirectModal
        :open="creating === 'start'"
        @close="creating = null"
        @created="(id: number, assetStatusCode: string) => openDetail(id, startMessage(assetStatusCode))"
      />
    </template>
  </UiBasePage>
</template>
