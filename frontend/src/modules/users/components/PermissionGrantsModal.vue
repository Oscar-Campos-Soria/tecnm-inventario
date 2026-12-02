<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { ApiError } from '../../../shared/api/http'
import UiButton from '../../../shared/components/UiButton.vue'
import UiModal from '../../../shared/components/UiModal.vue'
import { formatDate, todayIso } from '../../../shared/utils/format'
import { usersApi } from '../api'
import type { ManagedUser, PermissionGrants } from '../types'
import { confirmDialog } from '../../../shared/hooks/useConfirm'

// Delegar permisos a una persona además de los de su rol (users.manage). Los de administración no aparecen:
// el servidor no los ofrece ni los acepta.
const props = defineProps<{ user: ManagedUser | null }>()
const emit = defineEmits<{ close: [] }>()

const ids = { permission: useId(), expires: useId(), notes: useId() }
const data = ref<PermissionGrants | null>(null)
const error = ref('')
const notice = ref('')
const busy = ref(false)
const draft = ref({ permissionCode: '', expiresAt: '', notes: '' })

async function load(userId: number) {
  try {
    data.value = await usersApi.grants(userId)
    draft.value = { permissionCode: data.value.delegable[0]?.code ?? '', expiresAt: '', notes: '' }
  } catch (err) {
    error.value = err instanceof ApiError ? err.message : 'No se pudieron cargar los permisos.'
  }
}

watch(
  () => props.user?.userId,
  (userId) => {
    data.value = null
    error.value = ''
    notice.value = ''
    if (userId) load(userId)
  },
  { immediate: true },
)

const active = computed(() => data.value?.grants.filter((g) => !g.isExpired) ?? [])
const expired = computed(() => data.value?.grants.filter((g) => g.isExpired) ?? [])

async function grant() {
  if (!props.user || !draft.value.permissionCode) return
  busy.value = true
  error.value = ''
  try {
    await usersApi.grant(props.user.userId, {
      permissionCode: draft.value.permissionCode,
      // Fin del día elegido, en la hora local de quien delega.
      expiresAt: draft.value.expiresAt ? new Date(`${draft.value.expiresAt}T23:59:59`).toISOString() : null,
      notes: draft.value.notes.trim() || null,
    })
    notice.value = 'Permiso delegado. La persona lo verá en su menú al renovar su sesión.'
    await load(props.user.userId)
  } catch (err) {
    error.value = err instanceof ApiError ? err.message : 'No se pudo delegar el permiso.'
  } finally {
    busy.value = false
  }
}

async function revoke(grantId: number, version: number, name: string) {
  if (!props.user || !await confirmDialog(`¿Retirar «${name}» a ${props.user.firstName}?`)) return
  busy.value = true
  error.value = ''
  try {
    await usersApi.revoke(props.user.userId, grantId, version)
    notice.value = 'Permiso retirado.'
  } catch (err) {
    error.value =
      err instanceof ApiError && err.status === 409
        ? 'Alguien más cambió esta delegación. Recargamos la lista.'
        : err instanceof ApiError ? err.message : 'No se pudo retirar el permiso.'
  } finally {
    busy.value = false
    await load(props.user.userId)
  }
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-foreground'
</script>

<template>
  <UiModal :open="user !== null" :title="user ? `Permisos de ${user.firstName} ${user.lastName}` : ''" @close="emit('close')">
    <div class="space-y-4">
      <p v-if="notice" role="status" class="rounded-md bg-success/10 px-3 py-2 text-sm text-success">{{ notice }}</p>
      <p v-if="error" role="alert" class="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">{{ error }}</p>
      <p v-if="!data && !error" class="text-sm text-muted-foreground">Cargando…</p>

      <template v-if="data">
        <p class="text-sm text-secondary">
          Por su rol <strong class="text-foreground">{{ data.roleName }}</strong> ya tiene {{ data.rolePermissions.length }} permisos.
          Lo que delegues aquí se suma solo para esta persona.
        </p>

        <section aria-labelledby="delegados-vigentes">
          <h3 id="delegados-vigentes" class="mb-2 text-sm font-semibold text-foreground">Delegados</h3>
          <p v-if="active.length === 0" class="text-sm text-muted-foreground">Ninguno.</p>
          <ul v-else class="divide-y divide-border rounded-md border border-border">
            <li v-for="g in active" :key="g.grantId" class="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
              <div class="min-w-0 text-sm">
                <p class="font-medium text-foreground">{{ g.permissionName }}</p>
                <p class="text-xs text-muted-foreground">
                  {{ g.expiresAt ? `Vence el ${formatDate(g.expiresAt)}` : 'Sin vencimiento' }}<template v-if="g.createdByName">, lo dio {{ g.createdByName }}</template>
                </p>
                <p v-if="g.notes" class="text-xs text-secondary">{{ g.notes }}</p>
              </div>
              <UiButton variant="danger" :disabled="busy" @click="revoke(g.grantId, g.version, g.permissionName)">Retirar</UiButton>
            </li>
          </ul>
          <details v-if="expired.length" class="mt-2 text-sm">
            <summary class="cursor-pointer text-secondary">Vencidos ({{ expired.length }})</summary>
            <ul class="mt-1 space-y-1">
              <li v-for="g in expired" :key="g.grantId" class="flex items-center justify-between gap-2">
                <span class="text-muted-foreground">{{ g.permissionName }}, venció el {{ formatDate(g.expiresAt) }}</span>
                <UiButton :disabled="busy" @click="revoke(g.grantId, g.version, g.permissionName)">Quitar</UiButton>
              </li>
            </ul>
          </details>
        </section>

        <form v-if="data.delegable.length" novalidate class="space-y-3 border-t border-border pt-4" @submit.prevent="grant">
          <h3 class="text-sm font-semibold text-foreground">Delegar un permiso</h3>
          <div>
            <label :for="ids.permission" class="mb-1 block text-sm font-medium text-foreground">Permiso</label>
            <select :id="ids.permission" v-model="draft.permissionCode" :class="field">
              <option v-for="p in data.delegable" :key="p.code" :value="p.code">{{ p.name }} ({{ p.code }})</option>
            </select>
          </div>
          <div>
            <label :for="ids.expires" class="mb-1 block text-sm font-medium text-foreground">Vence (opcional)</label>
            <input :id="ids.expires" v-model="draft.expiresAt" type="date" :min="todayIso()" :class="field" />
            <p class="mt-1 text-xs text-muted-foreground">Vacío: dura hasta que lo retires. Útil para suplencias y vacaciones.</p>
          </div>
          <div>
            <label :for="ids.notes" class="mb-1 block text-sm font-medium text-foreground">Motivo (opcional)</label>
            <input :id="ids.notes" v-model="draft.notes" type="text" maxlength="300" :class="field" placeholder="Suplencia del técnico de turno" />
          </div>
          <div class="flex justify-end">
            <UiButton type="submit" variant="primary" :disabled="busy || !draft.permissionCode">Delegar</UiButton>
          </div>
        </form>
        <p v-else class="border-t border-border pt-4 text-sm text-muted-foreground">No queda nada por delegar: su rol o sus delegaciones ya cubren todo lo permitido.</p>
      </template>
    </div>
  </UiModal>
</template>
