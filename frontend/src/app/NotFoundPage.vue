<script setup lang="ts">
import UiBasePage from '../shared/components/UiBasePage.vue'
import { useRoute } from 'vue-router'

// Una dirección que no existe (enlace viejo, escrito a mano): se dice, en vez de llevar al inicio sin explicación.
const route = useRoute()
</script>

<template>
  <UiBasePage class="max-w-xl space-y-3 py-10">
    <p class="font-mono text-sm text-muted-foreground">{{ route.fullPath }}</p>
    <h1 class="font-display text-3xl font-medium text-foreground">Esta página no existe</h1>
    <p class="text-secondary">
      Puede que el enlace esté mal escrito o que la página se haya movido. Si llegaste desde un correo o un ticket, avísale a la mesa de ayuda.
    </p>
    <RouterLink
      to="/"
      class="inline-flex min-h-[44px] items-center rounded-md bg-primary px-4 text-sm font-semibold text-on-primary transition-colors duration-150 hover:bg-secondary"
    >
      Ir al inicio
    </RouterLink>
  </UiBasePage>
</template>
