<script setup lang="ts">
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import MaintenanceCalendar from '../components/MaintenanceCalendar.vue'
import MaintenanceList from '../components/MaintenanceList.vue'
import { pageQuery, queryToFilters, readPageView } from '../logic'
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

const tabs: { id: MaintenanceTab; label: string }[] = [
  { id: 'calendario', label: 'Calendario' },
  { id: 'lista', label: 'Lista' },
]
</script>

<template>
  <div class="space-y-5">
    <header>
      <h1 class="font-display text-2xl font-semibold text-foreground">Mantenimiento</h1>
      <p class="mt-1 text-sm text-muted-foreground">Calendario de lo programado y bitácora de todos los mantenimientos. Abre uno para ver su detalle.</p>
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
  </div>
</template>
