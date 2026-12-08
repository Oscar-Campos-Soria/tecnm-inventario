<script setup lang="ts">
import { computed } from 'vue'
import { useTheme } from '../hooks/useTheme'
import { nextMode, type ThemeMode } from '../utils/theme'

// Selector de tema: un botón que rota Automático -> Claro -> Oscuro (icono monitor / sol / luna).
defineProps<{ onSidebar?: boolean }>()
const { mode, setMode } = useTheme()
const LABELS: Record<ThemeMode, string> = { auto: 'Automático', light: 'Claro', dark: 'Oscuro' }
const label = computed(() => `Tema: ${LABELS[mode.value]}. Cambiar a ${LABELS[nextMode(mode.value)]}`)
const ICONS: Record<ThemeMode, string[]> = {
  auto: ['M3 5h18v11H3z', 'M8 20h8M12 16v4'],
  light: ['M12 8a4 4 0 100 8 4 4 0 000-8z', 'M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4'],
  dark: ['M20 14.5A8 8 0 019.5 4a8 8 0 1010.5 10.5z'],
}
</script>

<template>
  <button
    type="button"
    :aria-label="label"
    :title="label"
    :class="['flex size-11 shrink-0 cursor-pointer items-center justify-center rounded-lg transition-colors duration-150', onSidebar ? 'text-sidebar-foreground hover:bg-sidebar-hover focus-visible:outline-sidebar-foreground' : 'text-muted-foreground hover:bg-muted hover:text-foreground']"
    @click="setMode(nextMode(mode))"
  >
    <svg viewBox="0 0 24 24" class="size-5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path v-for="d in ICONS[mode]" :key="d" :d="d" />
    </svg>
  </button>
</template>
