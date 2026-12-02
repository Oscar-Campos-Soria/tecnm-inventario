<script setup lang="ts">
import { answerConfirm, pendingConfirm } from '../hooks/useConfirm'
import UiButton from './UiButton.vue'
import UiModal from './UiModal.vue'
</script>

<!-- Diálogo de confirmación compartido (confirmDialog); se monta una vez en App.vue. -->
<template>
  <UiModal :open="pendingConfirm !== null" title="Confirmar" @close="answerConfirm(false)">
    <div class="space-y-5">
      <p class="text-sm text-foreground">{{ pendingConfirm?.message }}</p>
      <div class="flex justify-end gap-2">
        <UiButton @click="answerConfirm(false)">Cancelar</UiButton>
        <UiButton :variant="pendingConfirm?.danger ? 'danger' : 'primary'" @click="answerConfirm(true)">
          {{ pendingConfirm?.confirmLabel }}
        </UiButton>
      </div>
    </div>
  </UiModal>
</template>
