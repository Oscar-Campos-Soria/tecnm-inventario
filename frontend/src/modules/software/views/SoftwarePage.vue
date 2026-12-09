<script setup lang="ts">
import UiBasePage from '../../../shared/components/UiBasePage.vue'
import { ref } from 'vue'
import LicensesTab from '../components/LicensesTab.vue'
import ProgramsTab from '../components/ProgramsTab.vue'

const tab = ref<'licencias' | 'programas'>('licencias')
const TABS = [
  { id: 'licencias', label: 'Licencias' },
  { id: 'programas', label: 'Programas' },
] as const
</script>

<template>
  <UiBasePage class="space-y-4">
    <header>
      <h1 class="font-display text-2xl font-semibold text-foreground">Software</h1>
      <p class="mt-1 text-sm text-muted-foreground">Programas del inventario y las licencias que ocupa cada equipo.</p>
    </header>

    <div role="tablist" aria-label="Secciones de software" class="flex gap-1 overflow-x-auto whitespace-nowrap border-b border-border">
      <button
        v-for="t in TABS"
        :id="`tab-${t.id}`"
        :key="t.id"
        type="button"
        role="tab"
        :aria-selected="tab === t.id"
        :aria-controls="`panel-${t.id}`"
        :class="['min-h-[44px] cursor-pointer border-b-2 px-4 text-sm font-medium transition-colors', tab === t.id ? 'border-accent text-accent-ink' : 'border-transparent text-secondary hover:text-foreground']"
        @click="tab = t.id"
      >
        {{ t.label }}
      </button>
    </div>

    <div :id="`panel-${tab}`" role="tabpanel" :aria-labelledby="`tab-${tab}`">
      <LicensesTab v-if="tab === 'licencias'" />
      <ProgramsTab v-else />
    </div>
  </UiBasePage>
</template>
