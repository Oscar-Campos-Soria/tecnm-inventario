<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ApiError } from '../../../shared/api/http'
import DocumentList from '../../../shared/components/DocumentList.vue'
import UiField from '../../../shared/components/UiField.vue'
import UiLoading from '../../../shared/components/UiLoading.vue'
import { useAuth } from '../../../shared/hooks/useAuth'
import { formatDate, formatDateTime } from '../../../shared/utils/format'
import { maintenanceApi } from '../api'
import MaintenanceStatusChip from '../components/MaintenanceStatusChip.vue'
import type { MaintenanceDetail } from '../types'

// Detalle de un mantenimiento (maintenance.view). Commit B: solo lectura.
const route = useRoute()
const { hasPermission } = useAuth()
// Evidencias: listar, subir y bajar exige maintenance.manage; con solo view no se muestran.
const canManage = computed(() => hasPermission('maintenance.manage'))

const numericId = computed(() => Number(route.params.maintenanceId))
const isValidId = computed(() => Number.isInteger(numericId.value) && numericId.value > 0)

type LoadState = 'loading' | 'ready' | 'not-found' | 'error'
const state = ref<LoadState>('loading')
const detail = ref<MaintenanceDetail | null>(null)

function load() {
  if (!isValidId.value) return
  state.value = 'loading'
  maintenanceApi
    .get(numericId.value)
    .then((record) => {
      detail.value = record
      state.value = 'ready'
    })
    .catch((err) => {
      // 404: no existe o está borrado lógicamente.
      state.value = err instanceof ApiError && err.status === 404 ? 'not-found' : 'error'
    })
}
watch(numericId, load, { immediate: true })

const money = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN', minimumFractionDigits: 2, maximumFractionDigits: 2 })
const cost = computed(() => (detail.value?.cost == null ? null : money.format(detail.value.cost)))
</script>

<template>
  <UiLoading v-if="isValidId && state === 'loading'">Cargando mantenimiento…</UiLoading>

  <div v-else-if="!isValidId || state === 'not-found'" class="space-y-3">
    <p class="font-medium text-foreground">El mantenimiento solicitado no existe.</p>
    <RouterLink to="/maintenance?tab=lista" class="text-sm text-primary underline-offset-2 hover:underline">Volver a la lista de mantenimientos</RouterLink>
  </div>

  <p v-else-if="state === 'error' || !detail" role="alert" class="text-sm text-destructive">No se pudo cargar el mantenimiento.</p>

  <div v-else class="space-y-6">
    <header class="space-y-1">
      <RouterLink to="/maintenance?tab=lista" class="text-sm text-secondary underline-offset-2 hover:underline">Mantenimiento</RouterLink>
      <div class="flex flex-wrap items-center gap-3">
        <h1 class="font-display text-2xl font-semibold text-foreground">Mantenimiento #{{ detail.maintenanceRecordId }}</h1>
        <MaintenanceStatusChip :status="detail.status" />
        <span class="chip chip-plain">{{ detail.maintenanceTypeName }}</span>
      </div>
    </header>

    <!--
      Commit C: aquí van las acciones según estado y permisos (maintenanceActions de logic.ts):
      iniciar, completar, cancelar, editar y borrar, con el 409 de versión y "Recargar".
    -->

    <section aria-labelledby="mant-activo" class="rounded-lg border border-border bg-card p-5">
      <h2 id="mant-activo" class="mb-3 font-display text-base font-semibold text-foreground">Activo</h2>
      <div class="flex flex-wrap items-center gap-3">
        <RouterLink
          v-if="!detail.assetIsDeleted"
          :to="`/assets/${detail.assetId}`"
          class="font-medium text-primary underline-offset-2 hover:underline"
        >
          {{ detail.assetInventoryCode }}
        </RouterLink>
        <span v-else class="font-medium text-foreground">{{ detail.assetInventoryCode }}</span>
        <span v-if="detail.assetHostname" class="text-sm text-muted-foreground">{{ detail.assetHostname }}</span>
        <span v-if="detail.assetIsDeleted" class="chip chip-danger">Activo eliminado</span>
      </div>
      <dl class="mt-3 grid gap-x-8 gap-y-3 sm:grid-cols-2">
        <UiField label="Estado del activo al iniciar" :value="detail.statusBefore?.name" />
        <UiField label="Estado del activo al cerrar o cancelar" :value="detail.statusAfter?.name" />
      </dl>
    </section>

    <section aria-labelledby="mant-datos" class="rounded-lg border border-border bg-card p-5">
      <h2 id="mant-datos" class="mb-3 font-display text-base font-semibold text-foreground">Datos</h2>
      <dl class="grid gap-x-8 gap-y-3 sm:grid-cols-2">
        <UiField label="Tipo" :value="detail.maintenanceTypeName" />
        <UiField label="Técnico" :value="detail.performedBy?.fullName" />
        <UiField label="Fecha programada" :value="formatDate(detail.scheduledAt)" />
        <UiField label="Inicio" :value="formatDateTime(detail.startedAt)" />
        <UiField label="Cierre" :value="formatDateTime(detail.performedAt)" />
        <UiField label="Próximo mantenimiento" :value="formatDate(detail.nextMaintenanceAt)" />
        <UiField label="Costo" :value="cost" />
        <UiField label="Incidente ligado">
          <template v-if="detail.incident">
            <RouterLink
              v-if="hasPermission('incidents.view')"
              :to="`/incidents/${detail.incident.id}`"
              class="text-primary underline-offset-2 hover:underline"
            >
              #{{ detail.incident.id }} {{ detail.incident.title }}
            </RouterLink>
            <template v-else>#{{ detail.incident.id }} {{ detail.incident.title }}</template>
            <span class="text-muted-foreground"> ({{ detail.incident.status }})</span>
          </template>
          <template v-else>—</template>
        </UiField>
        <UiField label="Descripción" :value="detail.description" multiline />
        <UiField label="Piezas usadas" :value="detail.partsUsed" multiline />
      </dl>
    </section>

    <section v-if="detail.status === 'CANCELADO'" aria-labelledby="mant-cancelacion" class="rounded-lg border border-border bg-card p-5">
      <h2 id="mant-cancelacion" class="mb-3 font-display text-base font-semibold text-foreground">Cancelación</h2>
      <dl class="grid gap-x-8 gap-y-3 sm:grid-cols-2">
        <UiField label="Fecha" :value="formatDateTime(detail.cancelledAt)" />
        <UiField label="Motivo" :value="detail.cancellationReason" multiline />
      </dl>
    </section>

    <section aria-labelledby="mant-registro" class="rounded-lg border border-border bg-card p-5">
      <h2 id="mant-registro" class="mb-3 font-display text-base font-semibold text-foreground">Registro</h2>
      <dl class="grid gap-x-8 gap-y-3 sm:grid-cols-2">
        <UiField label="Creado" :value="formatDateTime(detail.createdAt)" />
        <UiField label="Creado por" :value="detail.createdBy?.fullName" />
      </dl>
    </section>

    <DocumentList
      v-if="canManage"
      owner-type="MAINTENANCE"
      :owner-id="detail.maintenanceRecordId"
      :can-upload="canManage"
    />
  </div>
</template>
