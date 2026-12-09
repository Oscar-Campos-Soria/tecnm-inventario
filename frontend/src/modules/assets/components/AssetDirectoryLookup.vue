<script setup lang="ts">
import { ref } from 'vue'
import { ApiError } from '../../../shared/api/http'
import UiButton from '../../../shared/components/UiButton.vue'
import { assetsApi } from '../api'
import { resolveDirectoryUser } from '../directory'
import type { DirectoryUser } from '../types'

const emit = defineEmits<{ select: [payload: { userId: number; fullName: string }] }>()

const open = ref(false)
const query = ref('')
const results = ref<DirectoryUser[] | null>(null)
const searching = ref(false)
const busyId = ref<string | null>(null)
const error = ref('')
const notice = ref('')

async function search() {
  if (searching.value) return
  error.value = ''
  notice.value = ''
  const q = query.value.trim()
  if (q.length < 3) {
    error.value = 'Escribe al menos 3 caracteres (correo, matrícula o nombre completo).'
    return
  }
  searching.value = true
  try {
    results.value = await assetsApi.searchDirectory(q)
  } catch (err) {
    results.value = null
    error.value = err instanceof ApiError ? err.message : 'No se pudo consultar LoginControl.'
  } finally {
    searching.value = false
  }
}

async function choose(entry: DirectoryUser) {
  if (busyId.value) return
  busyId.value = entry.centralUserId
  error.value = ''
  try {
    const r = await resolveDirectoryUser(entry, assetsApi.importDirectoryUser)
    notice.value = r.created ? `Se dio de alta a ${r.fullName}.` : ''
    emit('select', { userId: r.userId, fullName: r.fullName })
  } catch (err) {
    error.value = err instanceof ApiError ? err.message : 'No se pudo dar de alta a la persona.'
  } finally {
    busyId.value = null
  }
}
</script>

<template>
  <div class="mt-2">
    <button
      type="button"
      class="min-h-[44px] text-sm font-medium text-primary underline hover:text-accent"
      :aria-expanded="open"
      aria-controls="directory-lookup"
      @click="open = !open"
    >
      ¿No aparece? Buscar en LoginControl
    </button>
    <div v-if="open" id="directory-lookup" class="mt-1 rounded-md border border-border bg-card p-3">
      <form class="flex flex-col gap-2 sm:flex-row" novalidate @submit.prevent="search">
        <input
          v-model="query"
          type="search"
          aria-label="Correo, matrícula o nombre completo"
          placeholder="Correo, matrícula o nombre completo"
          class="min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-foreground"
        />
        <UiButton type="submit" variant="secondary" :loading="searching" class="min-h-[44px] px-4">
          {{ searching ? 'Buscando…' : 'Buscar' }}
        </UiButton>
      </form>
      <p v-if="error" role="alert" class="mt-2 text-sm text-destructive-ink">{{ error }}</p>
      <p v-if="notice" role="status" class="mt-2 text-sm text-foreground">{{ notice }}</p>
      <p v-if="results && results.length === 0" role="status" class="mt-2 text-sm text-muted-foreground">
        No se encontró a nadie en LoginControl con ese dato.
      </p>
      <ul v-if="results && results.length" class="mt-2 divide-y divide-border">
        <li v-for="r in results" :key="r.centralUserId" class="flex flex-wrap items-center justify-between gap-2 py-2">
          <div class="min-w-0 text-sm">
            <p class="font-medium text-foreground">{{ r.fullName }}</p>
            <p class="break-all text-muted-foreground">{{ r.email }}</p>
            <p v-if="r.enrollmentNumber" class="text-muted-foreground">
              {{ r.enrollmentNumber }}<template v-if="r.career"> · {{ r.career }}</template><template v-if="r.semester"> · Semestre {{ r.semester }}</template>
            </p>
          </div>
          <UiButton
            variant="secondary"
            :loading="busyId === r.centralUserId"
            :disabled="busyId !== null"
            class="min-h-[44px] px-3"
            @click="choose(r)"
          >
            {{ r.localUserId != null ? 'Seleccionar' : 'Dar de alta y seleccionar' }}
          </UiButton>
        </li>
      </ul>
    </div>
  </div>
</template>
