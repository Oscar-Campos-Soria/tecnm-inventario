<script setup lang="ts">
import UiBasePage from '../../../shared/components/UiBasePage.vue'
import { onUnmounted, ref } from 'vue'
import { ApiError } from '../../../shared/api/http'
import UiButton from '../../../shared/components/UiButton.vue'
import UiLoading from '../../../shared/components/UiLoading.vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import { profileApi } from '../api'
import type { Profile } from '../types'

const { hasPermission } = useAuth()
const profile = ref<Profile | null>(null)
const loadError = ref('')

profileApi
  .get()
  .then((p) => (profile.value = p))
  .catch((err) => (loadError.value = err instanceof ApiError ? err.message : 'No se pudo cargar tu perfil.'))

// Código de un solo uso para la CLI `tecnm` (solo ADMIN): cuenta regresiva y copiar.
const cliCode = ref('')
const secondsLeft = ref(0)
const cliError = ref('')
const copied = ref(false)
const generating = ref(false)
let timer: ReturnType<typeof setInterval> | undefined

onUnmounted(() => clearInterval(timer))

async function generateCliCode() {
  if (generating.value) return
  generating.value = true
  cliError.value = ''
  copied.value = false
  try {
    const r = await profileApi.createCliCode()
    cliCode.value = r.code
    const expires = new Date(r.expiresAt).getTime()
    clearInterval(timer)
    const tick = () => {
      secondsLeft.value = Math.max(0, Math.round((expires - Date.now()) / 1000))
      if (secondsLeft.value === 0) {
        clearInterval(timer)
        cliCode.value = ''
      }
    }
    tick()
    timer = setInterval(tick, 1000)
  } catch (err) {
    cliError.value = err instanceof ApiError ? err.message : 'No se pudo generar el código.'
  } finally {
    generating.value = false
  }
}

async function copyCode() {
  try {
    await navigator.clipboard.writeText(cliCode.value)
    copied.value = true
  } catch {
    cliError.value = 'No se pudo copiar; selecciónalo y cópialo a mano.'
  }
}
</script>

<template>
  <UiBasePage class="max-w-2xl space-y-4">
    <header>
      <h1 class="font-display text-2xl font-semibold text-foreground">Mi perfil</h1>
      <p class="mt-1 text-sm text-muted-foreground">Tu cuenta institucional (LoginControl).</p>
    </header>

    <p v-if="loadError" role="alert" class="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ loadError }}</p>
    <UiLoading v-else-if="!profile">Cargando perfil…</UiLoading>

    <template v-else>
      <section aria-labelledby="cuenta" class="rounded-lg border border-border bg-card p-5">
        <h2 id="cuenta" class="mb-3 font-display text-base font-semibold text-foreground">Cuenta</h2>
        <dl class="grid grid-cols-[auto_1fr] gap-x-6 gap-y-1.5 text-sm">
          <dt class="text-muted-foreground">Nombre</dt><dd class="text-foreground">{{ profile.firstName }} {{ profile.lastName }}</dd>
          <dt class="text-muted-foreground">Usuario</dt><dd class="text-foreground">{{ profile.username }}</dd>
          <dt class="text-muted-foreground">Correo</dt><dd class="break-all text-foreground">{{ profile.email }}</dd>
          <dt class="text-muted-foreground">Rol</dt><dd class="text-foreground">{{ profile.roleName }}</dd>
        </dl>
        <p class="mt-3 text-xs text-muted-foreground">Tus datos y tu rol vienen de LoginControl y de la lista de administradores del servidor.</p>
      </section>

      <section v-if="hasPermission('users.view')" aria-labelledby="cli" class="rounded-lg border border-border bg-card p-5">
        <h2 id="cli" class="mb-1 font-display text-base font-semibold text-foreground">Código para la CLI</h2>
        <p class="mb-3 text-sm text-muted-foreground">
          La CLI <code>tecnm</code> pide este código para acciones de administrador (por ejemplo las API keys de la IA). Sirve una sola vez y vence en 5 minutos.
        </p>
        <p v-if="cliError" role="alert" class="mb-3 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ cliError }}</p>
        <div v-if="cliCode" class="mb-3 flex flex-wrap items-center gap-3">
          <output class="rounded-md bg-muted px-4 py-2 font-mono text-xl tracking-widest text-foreground">{{ cliCode }}</output>
          <UiButton @click="copyCode">{{ copied ? 'Copiado' : 'Copiar' }}</UiButton>
          <span class="text-sm text-muted-foreground" role="timer">Vence en {{ secondsLeft }} s</span>
        </div>
        <UiButton variant="primary" :disabled="generating" @click="generateCliCode">
          {{ generating ? 'Generando…' : cliCode ? 'Generar otro' : 'Generar código para la CLI' }}
        </UiButton>
      </section>
    </template>
  </UiBasePage>
</template>
