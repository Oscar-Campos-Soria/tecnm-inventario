<script setup lang="ts">
import { computed } from 'vue'
import UiButton from '../../../shared/components/UiButton.vue'
import LocationAssets from './LocationAssets.vue'
import type { LocationItem } from '../types'

// Mapa por niveles: el plantel muestra sus edificios; al abrir uno se ven sus hijos, y así hacia abajo.
// Los conteos suman toda la rama (la API los da por ubicación directa).
const props = defineProps<{
  locations: LocationItem[]
  currentId: number | null
  typeNameByCode: Map<string, string>
  canManage: boolean
}>()

const emit = defineEmits<{ open: [locationId: number | null]; addChild: [parentLocationId: number | null] }>()

const byId = computed(() => new Map(props.locations.map((l) => [l.locationId, l])))

const childrenByParent = computed(() => {
  const map = new Map<number | null, LocationItem[]>()
  for (const item of props.locations) {
    const siblings = map.get(item.parentLocationId)
    if (siblings) siblings.push(item)
    else map.set(item.parentLocationId, [item])
  }
  return map
})

// assetCount llega null cuando el rol no puede ver el inventario: entonces no se muestran números.
const showCounts = computed(() => props.locations.some((l) => l.assetCount != null))

const totals = computed(() => {
  const memo = new Map<number, { assets: number; attention: number }>()
  const visit = (item: LocationItem, depth: number): { assets: number; attention: number } => {
    const cached = memo.get(item.locationId)
    if (cached) return cached
    const sum = { assets: item.assetCount ?? 0, attention: item.attentionCount ?? 0 }
    if (depth < 20) {
      for (const child of childrenByParent.value.get(item.locationId) ?? []) {
        const t = visit(child, depth + 1)
        sum.assets += t.assets
        sum.attention += t.attention
      }
    }
    memo.set(item.locationId, sum)
    return sum
  }
  for (const item of props.locations) visit(item, 0)
  return memo
})

const current = computed(() => (props.currentId === null ? null : (byId.value.get(props.currentId) ?? null)))

const trail = computed(() => {
  const path: LocationItem[] = []
  let node = current.value
  let guard = 0
  while (node && guard++ < 20) {
    path.unshift(node)
    node = node.parentLocationId !== null ? (byId.value.get(node.parentLocationId) ?? null) : null
  }
  return path
})

const tiles = computed(() => childrenByParent.value.get(current.value?.locationId ?? null) ?? [])

// Silueta: una franja por hija, la primera abajo como la planta baja; máximo 6 para que no crezca sin fin.
function silhouette(item: LocationItem) {
  const kids = childrenByParent.value.get(item.locationId) ?? []
  return { bars: kids.slice(0, 6).reverse(), hidden: Math.max(0, kids.length - 6) }
}

function typeName(code: string) {
  return props.typeNameByCode.get(code) ?? code
}

function plural(n: number, one: string, many: string) {
  return `${n} ${n === 1 ? one : many}`
}
</script>

<template>
  <div class="space-y-4">
    <nav aria-label="Ruta en el mapa">
      <ol class="flex flex-wrap items-center gap-1 text-sm">
        <li>
          <button
            type="button"
            class="min-h-[44px] rounded-md px-2 font-medium text-primary underline-offset-2 hover:underline disabled:text-foreground disabled:no-underline"
            :disabled="current === null"
            :aria-current="current === null ? 'page' : undefined"
            @click="emit('open', null)"
          >
            Plantel
          </button>
        </li>
        <li v-for="(step, index) in trail" :key="step.locationId" class="flex items-center gap-1">
          <span aria-hidden="true" class="text-muted-foreground">›</span>
          <button
            type="button"
            class="min-h-[44px] rounded-md px-2 font-medium text-primary underline-offset-2 hover:underline disabled:text-foreground disabled:no-underline"
            :disabled="index === trail.length - 1"
            :aria-current="index === trail.length - 1 ? 'page' : undefined"
            @click="emit('open', step.locationId)"
          >
            {{ step.name }}
          </button>
        </li>
      </ol>
    </nav>

    <div class="flex flex-wrap items-end justify-between gap-3">
      <div>
        <h2 class="font-display text-xl font-semibold text-foreground">{{ current ? current.name : 'Edificios del plantel' }}</h2>
        <p v-if="current" class="text-sm text-muted-foreground">
          {{ typeName(current.locationTypeCode) }}, código {{ current.code }}
          <template v-if="showCounts">
            <span>, {{ plural(totals.get(current.locationId)?.assets ?? 0, 'activo', 'activos') }} en total</span>
          </template>
        </p>
      </div>
      <div class="flex flex-wrap gap-2">
        <RouterLink
          v-if="current"
          :to="`/locations/${current.locationId}`"
          class="inline-flex min-h-[44px] items-center rounded-md border border-border bg-card px-3 text-sm font-medium text-foreground hover:bg-muted"
        >
          Ver ficha
        </RouterLink>
        <UiButton v-if="canManage" @click="emit('addChild', current?.locationId ?? null)">
          {{ current ? 'Agregar aquí' : 'Nuevo edificio' }}
        </UiButton>
      </div>
    </div>

    <p v-if="tiles.length === 0" class="rounded-lg border border-dashed border-border px-4 py-6 text-center text-sm text-muted-foreground">
      {{ current ? 'No tiene sububicaciones.' : 'Aún no hay edificios registrados.' }}
    </p>

    <ul v-else class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
      <li v-for="item in tiles" :key="item.locationId">
        <button
          type="button"
          class="group flex h-full w-full flex-col gap-3 rounded-lg border border-border bg-card p-4 text-left transition-colors hover:border-accent focus-visible:border-accent"
          :aria-label="`Abrir ${item.name}`"
          @click="emit('open', item.locationId)"
        >
          <div class="flex items-start justify-between gap-2">
            <div class="min-w-0">
              <p class="truncate font-display text-base font-semibold text-foreground group-hover:text-primary">{{ item.name }}</p>
              <p class="text-sm text-muted-foreground">{{ typeName(item.locationTypeCode) }}, {{ item.code }}</p>
            </div>
            <span
              v-if="showCounts && (totals.get(item.locationId)?.attention ?? 0) > 0"
              class="chip-danger shrink-0"
              :title="'Equipos con falla o en mantenimiento'"
            >
              {{ plural(totals.get(item.locationId)?.attention ?? 0, 'requiere atención', 'requieren atención') }}
            </span>
          </div>

          <!-- Silueta del contenido: cada franja es una sububicación. -->
          <div v-if="silhouette(item).bars.length" class="flex flex-col gap-1" aria-hidden="true">
            <span v-if="silhouette(item).hidden" class="text-xs text-muted-foreground">+{{ silhouette(item).hidden }} más</span>
            <span
              v-for="bar in silhouette(item).bars"
              :key="bar.locationId"
              class="flex h-6 items-center rounded-sm px-2 text-xs"
              :class="showCounts && (totals.get(bar.locationId)?.attention ?? 0) > 0
                ? 'bg-state-fault/15 text-foreground ring-1 ring-inset ring-state-fault/50'
                : 'bg-muted text-muted-foreground'"
            >
              <span class="truncate">{{ bar.name }}</span>
            </span>
          </div>

          <p class="mt-auto text-sm text-secondary">
            {{ plural((childrenByParent.get(item.locationId) ?? []).length, 'sububicación', 'sububicaciones') }}
            <template v-if="showCounts">, {{ plural(totals.get(item.locationId)?.assets ?? 0, 'activo', 'activos') }}</template>
          </p>
        </button>
      </li>
    </ul>

    <!-- Activos de este nivel y de todo lo que contiene (solo con assets.view). -->
    <LocationAssets v-if="current && showCounts" :location-id="current.locationId" />
  </div>
</template>
