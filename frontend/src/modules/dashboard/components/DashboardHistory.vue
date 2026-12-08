<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiError } from '../../../shared/api/http'
import UiLoading from '../../../shared/components/UiLoading.vue'
import { dashboardApi } from '../api'
import { monthLabel, niceScale } from '../history'
import type { DashboardMonth } from '../types'

// Historial del panel (GET /api/dashboard/history). Una gráfica principal: altas hacia arriba y bajas
// hacia abajo sobre la misma línea base (un solo eje, misma unidad). Altas en el acento; bajas en el
// gris de "Dado de baja", el mismo que usa toda la app. Incidentes y tickets van aparte, en una tabla
// corta: otra forma, no una segunda gráfica del mismo tamaño.
const months = ref<DashboardMonth[] | null>(null)
const error = ref('')

dashboardApi
  .history(12)
  .then((r) => (months.value = r.months))
  .catch((err) => (error.value = err instanceof ApiError ? err.message : 'No se pudo cargar el historial.'))

// Geometría del SVG (unidades del viewBox; escala al ancho de la tarjeta).
const W = 720
const H = 240
const PAD = { top: 16, right: 8, bottom: 24, left: 36 }
const plotW = W - PAD.left - PAD.right
const half = (H - PAD.top - PAD.bottom) / 2
const baseY = PAD.top + half

const chart = computed(() => {
  const data = months.value ?? []
  const scale = niceScale(Math.max(0, ...data.flatMap((d) => [d.assetsCreated, d.assetsDisposed])))
  const slot = data.length ? plotW / data.length : plotW
  const barW = Math.min(24, slot - 2)
  const h = (v: number) => (v / scale.top) * half
  return {
    // Rejilla simétrica: el valor se lee igual arriba y abajo.
    ticks: [scale.ticks[2], scale.ticks[1], 0, scale.ticks[1], scale.ticks[2]].map((value, i) => ({
      value,
      y: PAD.top + (i * half) / 2,
    })),
    bars: data.map((d, i) => {
      const x = PAD.left + i * slot + (slot - barW) / 2
      return {
        month: d.month,
        created: d.assetsCreated,
        disposed: d.assetsDisposed,
        slotX: PAD.left + i * slot,
        slotW: slot,
        x,
        w: barW,
        up: barPath(x, barW, h(d.assetsCreated), 'up'),
        down: barPath(x, barW, h(d.assetsDisposed), 'down'),
        upTop: baseY - h(d.assetsCreated),
        downBottom: baseY + h(d.assetsDisposed),
      }
    }),
  }
})

// Columna desde la línea base: 4 px redondeados en el extremo del dato, recta en la base.
function barPath(x: number, w: number, h: number, dir: 'up' | 'down'): string {
  if (h <= 0) return ''
  const r = Math.min(4, w / 2, h)
  if (dir === 'up') {
    const top = baseY - h
    return `M${x},${baseY}V${top + r}Q${x},${top} ${x + r},${top}H${x + w - r}Q${x + w},${top} ${x + w},${top + r}V${baseY}Z`
  }
  const end = baseY + h
  return `M${x},${baseY}V${end - r}Q${x},${end} ${x + r},${end}H${x + w - r}Q${x + w},${end} ${x + w},${end - r}V${baseY}Z`
}

const totals = computed(() => ({
  created: (months.value ?? []).reduce((n, d) => n + d.assetsCreated, 0),
  disposed: (months.value ?? []).reduce((n, d) => n + d.assetsDisposed, 0),
}))

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`

// Tooltip con ratón o teclado sobre la columna completa del mes.
const active = ref<number | null>(null)
const tooltip = computed(() => {
  if (active.value === null || !months.value) return null
  const d = months.value[active.value]
  const bar = chart.value.bars[active.value]
  return {
    text: `${monthLabel(d.month, true)}: ${plural(d.assetsCreated, 'alta', 'altas')}, ${plural(d.assetsDisposed, 'baja', 'bajas')}`,
    left: ((bar.x + bar.w / 2) / W) * 100,
  }
})

// Tabla corta: últimos 6 meses, el más reciente arriba.
const recent = computed(() => (months.value ?? []).slice(-6).reverse())
</script>

<template>
  <section aria-labelledby="historial" class="space-y-3">
    <h2 id="historial" class="font-display text-lg font-medium text-foreground">Últimos 12 meses</h2>
    <p v-if="error" role="alert" class="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive-ink">{{ error }}</p>
    <UiLoading v-else-if="!months">Cargando historial…</UiLoading>
    <template v-else>
      <div class="grid gap-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
        <figure class="rounded-lg bg-card p-5 ring-1 ring-border">
          <figcaption class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-2">
            <span class="font-medium text-foreground">Altas y bajas de equipos</span>
            <span class="flex items-center gap-4 text-sm text-muted-foreground">
              <span class="flex items-center gap-2"><span class="size-3 rounded-sm bg-accent" aria-hidden="true" />Altas <span class="tabular-nums text-foreground">{{ totals.created }}</span></span>
              <span class="flex items-center gap-2"><span class="size-3 rounded-sm bg-state-disposed" aria-hidden="true" />Bajas <span class="tabular-nums text-foreground">{{ totals.disposed }}</span></span>
            </span>
          </figcaption>
          <div class="relative mt-4">
            <svg :viewBox="`0 0 ${W} ${H}`" class="block h-auto w-full" role="img" aria-label="Altas y bajas de equipos por mes; los datos están en la tabla de abajo.">
              <g v-for="(t, i) in chart.ticks" :key="i">
                <line :x1="PAD.left" :x2="W - PAD.right" :y1="t.y" :y2="t.y" :class="t.value === 0 ? 'stroke-muted-foreground/40' : 'stroke-border'" stroke-width="1" />
                <text :x="PAD.left - 8" :y="t.y" dy="0.32em" text-anchor="end" class="fill-muted-foreground font-mono text-[11px]">{{ t.value }}</text>
              </g>
              <g
                v-for="(b, i) in chart.bars"
                :key="b.month"
                tabindex="0"
                class="outline-none"
                :aria-label="`${monthLabel(b.month, true)}: ${plural(b.created, 'alta', 'altas')}, ${plural(b.disposed, 'baja', 'bajas')}`"
                @mouseenter="active = i"
                @mouseleave="active = null"
                @focus="active = i"
                @blur="active = null"
              >
                <!-- Zona de hover del alto del gráfico, más grande que las barras. -->
                <rect :x="b.slotX" :y="PAD.top" :width="b.slotW" :height="half * 2" :class="active === i ? 'fill-muted' : 'fill-transparent'" />
                <path v-if="b.up" :d="b.up" class="fill-accent" />
                <path v-if="b.down" :d="b.down" class="fill-state-disposed" />
                <text :x="b.x + b.w / 2" :y="H - 6" text-anchor="middle" :class="['font-mono text-[11px]', i === chart.bars.length - 1 ? 'fill-foreground' : 'fill-muted-foreground']">{{ monthLabel(b.month) }}</text>
              </g>
              <!-- Etiqueta directa solo en el mes actual. -->
              <template v-if="chart.bars.length">
                <text :x="chart.bars[chart.bars.length - 1].x + chart.bars[chart.bars.length - 1].w / 2" :y="chart.bars[chart.bars.length - 1].upTop - 6" text-anchor="middle" class="fill-foreground font-mono text-[11px]">{{ chart.bars[chart.bars.length - 1].created }}</text>
                <text :x="chart.bars[chart.bars.length - 1].x + chart.bars[chart.bars.length - 1].w / 2" :y="chart.bars[chart.bars.length - 1].downBottom + 14" text-anchor="middle" class="fill-foreground font-mono text-[11px]">{{ chart.bars[chart.bars.length - 1].disposed }}</text>
              </template>
            </svg>
            <div
              v-if="tooltip"
              role="status"
              class="pointer-events-none absolute top-0 -translate-x-1/2 -translate-y-full whitespace-nowrap rounded-md bg-foreground px-2 py-1 text-xs text-background shadow-sm"
              :style="{ left: `${tooltip.left}%` }"
            >
              {{ tooltip.text }}
            </div>
          </div>
        </figure>

        <section aria-labelledby="actividad" class="rounded-lg bg-card p-5 ring-1 ring-border">
          <h3 id="actividad" class="font-medium text-foreground">Incidentes y tickets</h3>
          <table class="mt-3 w-full text-sm">
            <thead>
              <tr class="text-left text-muted-foreground">
                <th scope="col" class="pb-2 font-normal">Mes</th>
                <th scope="col" class="pb-2 text-right font-normal">Incidentes</th>
                <th scope="col" class="pb-2 text-right font-normal">Tickets</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(d, i) in recent" :key="d.month" class="border-t border-border">
                <th scope="row" :class="['py-2 text-left', i === 0 ? 'font-medium text-foreground' : 'font-normal text-secondary']">{{ monthLabel(d.month, true) }}</th>
                <td class="py-2 text-right font-mono tabular-nums text-foreground">{{ d.incidentsReported }}</td>
                <td class="py-2 text-right font-mono tabular-nums text-foreground">{{ d.ticketsCreated }}</td>
              </tr>
            </tbody>
          </table>
        </section>
      </div>

      <details class="rounded-lg bg-card p-4 ring-1 ring-border">
        <summary class="cursor-pointer text-sm font-medium text-foreground">Ver los 12 meses en tabla</summary>
        <div class="mt-3 overflow-x-auto">
          <table class="w-full text-sm">
            <thead>
              <tr class="text-left text-muted-foreground">
                <th scope="col" class="py-1 pr-4 font-normal">Mes</th>
                <th scope="col" class="py-1 pr-4 text-right font-normal">Altas</th>
                <th scope="col" class="py-1 pr-4 text-right font-normal">Bajas</th>
                <th scope="col" class="py-1 pr-4 text-right font-normal">Incidentes</th>
                <th scope="col" class="py-1 pr-4 text-right font-normal">Tickets</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in months" :key="d.month" class="border-t border-border">
                <th scope="row" class="py-1 pr-4 text-left font-normal text-foreground">{{ monthLabel(d.month, true) }}</th>
                <td class="py-1 pr-4 text-right font-mono tabular-nums text-foreground">{{ d.assetsCreated }}</td>
                <td class="py-1 pr-4 text-right font-mono tabular-nums text-foreground">{{ d.assetsDisposed }}</td>
                <td class="py-1 pr-4 text-right font-mono tabular-nums text-foreground">{{ d.incidentsReported }}</td>
                <td class="py-1 pr-4 text-right font-mono tabular-nums text-foreground">{{ d.ticketsCreated }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </details>
    </template>
  </section>
</template>
