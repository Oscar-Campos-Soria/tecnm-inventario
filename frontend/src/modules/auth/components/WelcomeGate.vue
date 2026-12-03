<script setup lang="ts">
// Pantalla informativa de primer ingreso (alta por LoginControl de profesor/personal).
// Solo informa: ambas opciones entran como USUARIO_GENERAL. Se muestra una vez
// (bandera welcome_seen en el servidor). El alumno nunca la ve.
import { computed, ref } from 'vue'
import UiModal from '../../../shared/components/UiModal.vue'
import UiButton from '../../../shared/components/UiButton.vue'
import { useAuth } from '../../../shared/hooks/useAuth'

const { session, markWelcomeSeen } = useAuth()
const step = ref<'choose' | 'contact'>('choose')

const open = computed(() => session.value !== null && !session.value.welcomeSeen)

function finish() {
  step.value = 'choose'
  void markWelcomeSeen()
}
</script>

<template>
  <UiModal :open="open" title="Estás por entrar a TecNM Tickets" @close="finish">
    <div v-if="step === 'choose'" class="space-y-4">
      <p class="text-sm text-muted-foreground">
        Tu cuenta institucional ya tiene acceso. Entrarás como <strong>usuario general</strong>:
        puedes levantar tickets y dar seguimiento a los tuyos.
      </p>
      <div class="flex flex-col gap-2">
        <UiButton variant="primary" @click="finish">Voy a levantar un ticket</UiButton>
        <UiButton variant="secondary" @click="step = 'contact'">Creo que debería tener más acceso</UiButton>
      </div>
    </div>

    <div v-else class="space-y-4">
      <p class="text-sm text-muted-foreground">
        Tu cuenta no tiene un rol más allá de usuario general. Para un cambio de rol
        (técnico, responsable de área o administrador), <strong>comunícate con el departamento
          correspondiente</strong>; ahí lo asignan.
      </p>
      <p class="text-sm text-muted-foreground">Mientras tanto, puedes entrar y levantar tickets.</p>
      <div class="flex flex-col gap-2">
        <UiButton variant="primary" @click="finish">Entendido, continuar</UiButton>
        <UiButton variant="secondary" @click="step = 'choose'">Volver</UiButton>
      </div>
    </div>
  </UiModal>
</template>
