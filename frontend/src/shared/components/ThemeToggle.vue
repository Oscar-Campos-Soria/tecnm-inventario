<script setup lang="ts">
import { useTheme } from '../hooks/useTheme'

// Interruptor de modo oscuro: cada clic alterna claro/oscuro. Hasta el primer clic sigue al sistema.
// En la barra lateral móvil solo el icono (no cabe el texto).
defineProps<{ onSidebar?: boolean }>()
const { dark, toggle } = useTheme()
const SUN = ['M12 8a4 4 0 100 8 4 4 0 000-8z', 'M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4']
const MOON = ['M20 14.5A8 8 0 019.5 4a8 8 0 1010.5 10.5z']
</script>

<template>
  <button
    type="button"
    role="switch"
    :aria-checked="dark"
    aria-label="Modo oscuro"
    :title="dark ? 'Cambiar a modo claro' : 'Cambiar a modo oscuro'"
    :class="['flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-lg transition-colors duration-150', onSidebar ? 'size-11 text-sidebar-foreground hover:bg-sidebar-hover focus-visible:outline-sidebar-foreground' : 'border border-border px-3 text-sm text-muted-foreground hover:bg-muted hover:text-foreground']"
    @click="toggle"
  >
    <svg viewBox="0 0 24 24" class="size-5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      <path v-for="d in dark ? MOON : SUN" :key="d" :d="d" />
    </svg>
    <span v-if="!onSidebar" aria-hidden="true">{{ dark ? 'Modo oscuro' : 'Modo claro' }}</span>
  </button>
</template>
