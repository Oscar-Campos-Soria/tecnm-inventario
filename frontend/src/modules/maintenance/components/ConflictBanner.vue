<script setup lang="ts">
import UiButton from '../../../shared/components/UiButton.vue'
import type { ActionError } from '../useMaintenanceAction'

// Error de una acción dentro de su modal. 409 de versión: mensaje y "Recargar"
// (vuelve a pedir el detalle y cierra el modal; nunca reintenta solo).
// 409 por documentos y cualquier otro error: el mensaje tal cual, sin "Recargar".
defineProps<{ error: ActionError | null }>()
const emit = defineEmits<{ reload: [] }>()
</script>

<template>
  <div v-if="error" role="alert" class="flex flex-wrap items-center gap-3 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">
    <p class="min-w-0 flex-1">{{ error.message }}</p>
    <UiButton v-if="error.kind === 'version'" @click="emit('reload')">Recargar</UiButton>
  </div>
</template>
