<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { ApiError } from '../../../shared/api/http'
import UiBasePage from '../../../shared/components/UiBasePage.vue'
import UiButton from '../../../shared/components/UiButton.vue'
import UiLoading from '../../../shared/components/UiLoading.vue'
import { confirmDialog } from '../../../shared/hooks/useConfirm'
import { usersApi } from '../api'
import { confirmRoleChange, roleLabel, roleOptionsFor } from '../roles'
import type { AssignableRole, PagedResult, UserAccount } from '../types'

// Asignar el rol TECNICO o USUARIO_GENERAL (users.roles.assign, solo ADMIN). ADMIN no se asigna aquí:
// sale de ADMIN_EMAILS en cada login. Las cuentas nacen al entrar por LoginControl.
const result = ref<PagedResult<UserAccount> | null>(null)
const page = ref(1)
const search = ref('')
const debounced = ref('')
const error = ref('')
const conflict = ref('')
const notice = ref('')
const busy = ref<number | null>(null)

let timer: ReturnType<typeof setTimeout> | undefined
watch(search, (v) => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    debounced.value = v.trim()
    page.value = 1
  }, 250)
})
onBeforeUnmount(() => clearTimeout(timer))

function load() {
  conflict.value = ''
  usersApi
    .accounts(page.value, debounced.value)
    .then((r) => {
      error.value = ''
      result.value = r
    })
    .catch((err) => (error.value = err instanceof ApiError ? err.message : 'No se pudieron cargar los usuarios.'))
}
watch([debounced, page], load, { immediate: true })

async function changeRole(account: UserAccount, event: Event) {
  const select = event.target as HTMLSelectElement
  const role = select.value as AssignableRole
  // El select muestra el rol guardado hasta que el servidor confirme el cambio.
  select.value = account.roleCode
  if (role === account.roleCode) return
  if (!(await confirmDialog(confirmRoleChange(account, role), { confirmLabel: 'Cambiar rol' }))) return

  busy.value = account.userId
  error.value = ''
  conflict.value = ''
  notice.value = ''
  try {
    const saved = await usersApi.assignRole(account, role)
    account.roleCode = saved.roleCode
    account.version = saved.version
    notice.value = `${account.fullName} ahora es ${roleLabel(saved.roleCode)}.`
  } catch (err) {
    if (err instanceof ApiError && err.status === 409) {
      conflict.value = `Otra persona modificó la cuenta de ${account.fullName} mientras tanto. Recarga la lista e inténtalo de nuevo.`
    } else {
      error.value = err instanceof ApiError ? err.message : 'No se pudo cambiar el rol.'
    }
  } finally {
    busy.value = null
  }
}

const field = 'min-h-[44px] rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <UiBasePage class="space-y-4">
    <header>
      <h1 class="font-display text-2xl font-semibold text-foreground">Usuarios</h1>
      <p class="mt-1 text-sm text-muted-foreground">
        Asigna quién es técnico. Las cuentas se crean solas al entrar por LoginControl; los administradores se definen en la configuración (ADMIN_EMAILS).
      </p>
    </header>

    <div>
      <label for="users-search" class="sr-only">Buscar</label>
      <input id="users-search" v-model="search" type="search" placeholder="Nombre, usuario o correo" :class="[field, 'w-full sm:w-80']" />
    </div>

    <p v-if="notice" role="status" class="rounded-md bg-success/10 px-3 py-2 text-sm text-success">{{ notice }}</p>
    <div v-if="conflict" role="alert" class="flex flex-wrap items-center gap-3 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">
      <p class="min-w-0 flex-1">{{ conflict }}</p>
      <UiButton @click="load">Recargar</UiButton>
    </div>
    <p v-if="error" role="alert" class="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ error }}</p>
    <UiLoading v-if="!result && !error">Cargando usuarios…</UiLoading>

    <div v-else-if="result" class="overflow-x-auto rounded-lg border border-border bg-card">
      <table class="w-full min-w-[40rem] text-left text-sm">
        <thead>
          <tr class="border-b border-border bg-muted">
            <th scope="col" class="px-4 py-2.5 font-semibold text-foreground">Persona</th>
            <th scope="col" class="px-4 py-2.5 font-semibold text-foreground">Estado</th>
            <th scope="col" class="px-4 py-2.5 font-semibold text-foreground">Rol</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="result.items.length === 0">
            <td colspan="3" class="px-4 py-6 text-center text-muted-foreground">Ningún usuario coincide.</td>
          </tr>
          <tr v-for="u in result.items" :key="u.userId" class="border-b border-border last:border-0">
            <td class="px-4 py-3">
              <RouterLink :to="{ name: 'user-custody', params: { userId: u.userId } }" class="font-medium text-primary hover:underline">{{ u.fullName }}</RouterLink>
              <p class="text-xs text-muted-foreground">{{ u.username }}, {{ u.email }}</p>
            </td>
            <td class="px-4 py-3 capitalize text-secondary">{{ u.status }}</td>
            <td class="px-4 py-3">
              <template v-if="roleOptionsFor(u).length > 0">
                <label :for="`role-${u.userId}`" class="sr-only">Rol de {{ u.fullName }}</label>
                <select
                  :id="`role-${u.userId}`"
                  :value="u.roleCode"
                  :disabled="busy === u.userId"
                  :class="[field, 'cursor-pointer']"
                  @change="changeRole(u, $event)"
                >
                  <option v-for="o in roleOptionsFor(u)" :key="o.value" :value="o.value">{{ o.label }}</option>
                </select>
              </template>
              <span v-else class="text-secondary">
                {{ roleLabel(u.roleCode) }}<span v-if="u.roleCode !== 'ADMIN'" class="ml-1 text-xs text-muted-foreground">(tu cuenta)</span>
              </span>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <nav v-if="result && result.totalPages > 1" class="flex items-center justify-between" aria-label="Paginación de usuarios">
      <p class="text-sm text-muted-foreground">Página {{ result.pageNumber }} de {{ result.totalPages }}</p>
      <div class="flex gap-2">
        <UiButton :disabled="page <= 1" @click="page--">Anterior</UiButton>
        <UiButton :disabled="page >= result.totalPages" @click="page++">Siguiente</UiButton>
      </div>
    </nav>
  </UiBasePage>
</template>
