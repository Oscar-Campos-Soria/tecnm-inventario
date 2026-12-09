<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { authApi } from '../../../shared/api/auth'
import BrandMark from '../../../shared/components/BrandMark.vue'

// Códigos que devuelve el receptor de LoginControl en /login?error=... (CentralLoginHandler).
const ERRORS: Record<string, string> = {
  central_sin_acceso: 'Tu cuenta institucional aún no tiene acceso al inventario. Pide acceso al administrador.',
  central_fallido: 'No se pudo completar el acceso desde LoginControl. Vuelve a abrir el inventario desde tu panel.',
  central_no_configurado: 'El acceso con cuenta institucional no está habilitado en este servidor.',
}

const route = useRoute()
const error = ref(ERRORS[String(route.query.error ?? '')] ?? '')
const centralLoginUrl = ref<string | null>(null)
const loaded = ref(false)
const devLogins = ref<{ label: string; email: string }[]>([])
const otherEmail = ref('')
const goTo = (url: string) => window.location.assign(url)

// El simulador hace el recorrido completo de LoginControl (ticket, código, canje) y vuelve con la sesión abierta.
const devLaunch = (email: string) => `/api/modules/dev-launch?email=${encodeURIComponent(email)}`

onMounted(() => {
  authApi
    .providers()
    .then((info) => {
      centralLoginUrl.value = info.centralLoginUrl
      devLogins.value = info.devLogins ?? []
    })
    .catch(() => (centralLoginUrl.value = null))
    .finally(() => (loaded.value = true))
})
</script>

<template>
  <div>
    <div class="mb-8 md:hidden">
      <BrandMark size="h-10 w-10" />
    </div>

    <h1 class="font-display text-2xl font-semibold text-foreground">Inicia sesión</h1>
    <p class="mt-1.5 text-sm text-muted-foreground">
      Mesa de ayuda e inventario de activos tecnológicos del TecNM.
    </p>

    <p v-if="error" role="alert" class="mt-6 rounded-lg bg-destructive/10 px-3.5 py-2.5 text-sm text-destructive-ink">
      {{ error }}
    </p>

    <!-- El acceso empieza en LoginControl: desde su panel se abre el inventario. -->
    <a
      v-if="centralLoginUrl"
      :href="centralLoginUrl"
      rel="noreferrer"
      class="mt-8 flex min-h-[52px] w-full items-center justify-center gap-3 rounded-lg bg-primary px-4 text-base font-semibold text-on-primary transition-colors duration-150 hover:bg-secondary"
    >
      Entrar con LoginControl
    </a>
    <p v-else-if="loaded && devLogins.length === 0" class="mt-8 text-sm text-muted-foreground">
      El acceso con LoginControl no está configurado en este servidor.
    </p>

    <!-- Solo con el simulador de LoginControl (Development + DevStub): nunca llega en producción. -->
    <section v-if="devLogins.length > 0" class="mt-6 rounded-lg border-2 border-dashed border-state-maintenance bg-state-maintenance/10 p-4" aria-labelledby="dev-login">
      <h2 id="dev-login" class="flex items-center gap-2 text-sm font-semibold text-foreground"><span class="chip chip-warning">PRUEBA</span>Modo prueba — solo desarrollo</h2>
      <p class="mt-1 text-xs text-muted-foreground">Simula LoginControl: entra sin contraseña con el correo elegido.</p>
      <div class="mt-3 grid gap-2">
        <a
          v-for="d in devLogins"
          :key="d.email"
          :href="devLaunch(d.email)"
          class="flex min-h-[44px] w-full items-center justify-center rounded-lg border border-border bg-card px-4 text-sm font-semibold text-foreground transition-colors duration-150 hover:bg-muted"
        >
          {{ d.label === devLogins[0]?.label ? 'Entrar como administrador' : 'Entrar como usuario general' }}
          <span class="ml-2 font-normal text-muted-foreground">{{ d.email }}</span>
        </a>
      </div>
      <form class="mt-3 flex gap-2" @submit.prevent="otherEmail && goTo(devLaunch(otherEmail.trim()))">
        <input v-model="otherEmail" type="email" placeholder="otro@test.local" aria-label="Otro correo de prueba" class="min-h-[40px] flex-1 rounded-lg border border-border bg-card px-3 text-sm" />
        <button type="submit" class="min-h-[40px] rounded-lg border border-border px-3 text-sm font-semibold hover:bg-muted">Entrar</button>
      </form>
    </section>
  </div>
</template>
