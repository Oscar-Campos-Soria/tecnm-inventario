<script setup lang="ts">
import { onBeforeUnmount, ref, useId, watch } from 'vue'
import { maintenanceApi } from '../api'

// Buscador de equipo (el que tenía la pantalla anterior de programados). Busca con
// GET /api/assets?search= (assets.view) a partir de 2 letras, con debounce.
export interface PickedAsset {
  assetId: number
  inventoryCode: string
}

const model = defineModel<PickedAsset | null>({ required: true })
defineProps<{ label?: string }>()

const inputId = useId()
const search = ref('')
const results = ref<{ assetId: number; inventoryCode: string; assetTypeName: string }[]>([])
const searching = ref(false)

let timer: ReturnType<typeof setTimeout> | undefined
let requestId = 0
watch(search, (value) => {
  clearTimeout(timer)
  const term = value.trim()
  if (term.length < 2) {
    results.value = []
    return
  }
  timer = setTimeout(() => {
    const current = ++requestId
    searching.value = true
    maintenanceApi
      .searchAssets(term)
      .then((list) => current === requestId && (results.value = list))
      .catch(() => current === requestId && (results.value = []))
      .finally(() => current === requestId && (searching.value = false))
  }, 250)
})
onBeforeUnmount(() => clearTimeout(timer))

function pick(asset: { assetId: number; inventoryCode: string }) {
  model.value = { assetId: asset.assetId, inventoryCode: asset.inventoryCode }
  search.value = ''
  results.value = []
}

const field = 'min-h-[44px] w-full rounded-md border border-border bg-background px-3 text-sm text-foreground'
</script>

<template>
  <div>
    <label :for="inputId" class="mb-1 block text-sm font-medium text-foreground">{{ label ?? 'Equipo' }}</label>
    <p v-if="model" class="flex min-h-[44px] items-center justify-between rounded-md border border-border px-3 text-sm">
      <span class="font-medium text-foreground">{{ model.inventoryCode }}</span>
      <button type="button" class="cursor-pointer text-accent-ink hover:underline" @click="model = null">Cambiar</button>
    </p>
    <div v-else class="relative">
      <input :id="inputId" v-model="search" type="search" autocomplete="off" placeholder="Buscar por código, serie o hostname" :class="field" />
      <p v-if="searching" class="mt-1 text-xs text-muted-foreground">Buscando…</p>
      <ul v-else-if="results.length" class="absolute z-10 mt-1 max-h-48 w-full overflow-auto rounded-md border border-border bg-card shadow">
        <li v-for="asset in results" :key="asset.assetId">
          <button type="button" class="w-full cursor-pointer px-3 py-2 text-left text-sm hover:bg-muted" @click="pick(asset)">
            <span class="font-medium text-foreground">{{ asset.inventoryCode }}</span>
            <span class="text-muted-foreground"> · {{ asset.assetTypeName }}</span>
          </button>
        </li>
      </ul>
      <p v-else-if="search.trim().length >= 2" class="mt-1 text-xs text-muted-foreground">Sin resultados.</p>
    </div>
  </div>
</template>
