<script setup lang="ts">
import ThemeToggle from '../../shared/components/ThemeToggle.vue'
import BrandMark from '../../shared/components/BrandMark.vue'

/**
 * Layout para pantallas fuera de la aplicación autenticada (login,
 * recuperación de acceso): panel institucional a la izquierda con la
 * etiqueta de inventario y su historial, formulario a la derecha. En móvil
 * solo queda el formulario.
 */

// Vida de un equipo de ejemplo, con los mismos colores de estado que usa la app.
const HISTORY = [
  { label: 'Alta en el inventario', date: '12 ene', chip: 'chip-success', status: 'Disponible' },
  { label: 'Entregada a Redes', date: '20 ene', chip: 'chip-info', status: 'Asignado' },
  { label: 'No enciende la pantalla', date: '4 mar', chip: 'chip-danger', status: 'Con falla' },
  { label: 'Cambio de panel', date: '6 mar', chip: 'chip-warning', status: 'En mantenimiento' },
  { label: 'De vuelta al laboratorio', date: '9 mar', chip: 'chip-info', status: 'Asignado' },
]

// El ticket de la falla del 4 de marzo, con los estados y colores de la mesa de ayuda (tickets/labels.ts).
const TICKET = [
  { label: 'Levantado', date: '4 mar', chip: 'chip-info', status: 'Abierto' },
  { label: 'Lo toma Soporte', date: '4 mar', chip: 'chip-warning', status: 'En atención' },
  { label: 'Panel cambiado', date: '6 mar', chip: 'chip-success', status: 'Resuelto' },
]
</script>

<template>
  <div class="grid min-h-screen bg-card md:grid-cols-[minmax(0,6fr)_minmax(0,5fr)]">
    <aside class="relative hidden overflow-hidden bg-sidebar text-sidebar-foreground md:flex md:flex-col md:justify-between md:gap-10 md:p-10 lg:p-14">
      <div class="flex items-center gap-3">
        <BrandMark inverted />
        <span class="font-display text-lg font-semibold">TecNM Tickets and Inv</span>
      </div>

      <!-- Etiqueta de inventario: el objeto que lleva cada activo, imprimiendo su historia; encima, el ticket de su falla. -->
      <div class="relative mx-auto w-full max-w-[27rem] pb-40">
        <figure aria-hidden="true" class="asset-tag relative w-full rounded-lg bg-card p-6 text-foreground lg:p-7">
          <span class="absolute right-6 top-6 size-4 rounded-full bg-sidebar" />
          <p class="text-sm text-muted-foreground">Computadora, Laboratorio de redes</p>
          <p class="mt-1 font-mono text-4xl font-medium tabular-nums text-primary">TEC-LAB-0142</p>
          <ol class="mt-5 border-t-2 border-foreground">
            <li
              v-for="(event, i) in HISTORY"
              :key="i"
              class="tag-line flex items-center gap-3 border-b border-border py-2.5 text-sm"
              :style="{ '--i': i }"
            >
              <span class="w-12 shrink-0 text-muted-foreground tabular-nums">{{ event.date }}</span>
              <span class="min-w-0 flex-1 truncate font-medium">{{ event.label }}</span>
              <span :class="['chip', event.chip]">{{ event.status }}</span>
            </li>
          </ol>
        </figure>

        <figure
          aria-hidden="true"
          class="ticket-slip absolute bottom-0 right-0 w-[20rem] overflow-hidden rounded-lg bg-card py-4 pl-6 pr-5 text-foreground shadow-xl before:absolute before:inset-y-0 before:left-0 before:w-1 before:bg-priority-high lg:-right-10"
        >
          <div class="flex items-center justify-between gap-3">
            <p class="font-mono text-sm font-medium tabular-nums text-primary">TK-001284</p>
            <span class="text-xs font-medium text-priority-high">Prioridad alta</span>
          </div>
          <p class="mt-1 font-medium">No enciende la pantalla</p>
          <p class="text-xs text-muted-foreground">TEC-LAB-0142 · Laboratorio de redes</p>
          <ol class="mt-3 border-t border-foreground">
            <li
              v-for="(step, i) in TICKET"
              :key="i"
              class="ticket-line flex items-center gap-2.5 border-b border-border py-1.5 text-xs"
              :style="{ '--i': i }"
            >
              <span class="w-10 shrink-0 text-muted-foreground tabular-nums">{{ step.date }}</span>
              <span class="min-w-0 flex-1 truncate">{{ step.label }}</span>
              <span :class="['chip', step.chip]">{{ step.status }}</span>
            </li>
          </ol>
        </figure>
      </div>

      <div class="max-w-xl">
        <p class="font-display text-3xl font-medium leading-tight text-balance lg:text-4xl">Cada equipo y cada ticket del campus, con su historia completa</p>
        <p class="mt-3 max-w-md leading-relaxed text-sidebar-muted">
          Reporta una falla y síguela hasta que se resuelva, con la historia de cada equipo en un solo registro auditado.
        </p>
      </div>
    </aside>

    <main class="relative flex items-center justify-center px-4 py-10 sm:px-8">
      <div class="absolute right-3 top-3"><ThemeToggle /></div>
      <div class="page-enter w-full max-w-sm">
        <slot />
      </div>
    </main>
  </div>
</template>
