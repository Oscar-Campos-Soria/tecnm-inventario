<script setup lang="ts">
import UiBasePage from '../../../shared/components/UiBasePage.vue'
import { computed } from 'vue'
import NavIcon from '../../../shared/components/NavIcon.vue'
import DashboardHistory from '../components/DashboardHistory.vue'
import DashboardMetrics from '../components/DashboardMetrics.vue'
import { useAuth } from '../../../shared/hooks/useAuth'

const { session, hasPermission } = useAuth()

interface Shortcut {
  to: string
  title: string
  text: string
  icon: string[]
  permission: string
}

// Lo que cada rol hace más seguido; solo aparece lo que su permiso permite.
const SHORTCUTS: Shortcut[] = [
  {
    to: '/tickets?nuevo=1',
    title: 'Pedir ayuda',
    text: 'Levanta un ticket: falla de equipo, software, cuentas o red.',
    icon: ['M12 5v14M5 12h14'],
    permission: 'tickets.create',
  },
  {
    to: '/tickets',
    title: 'Tickets',
    text: 'Sigue tus solicitudes o atiende la bandeja.',
    icon: ['M4 7a2 2 0 012-2h12a2 2 0 012 2v2a2 2 0 000 4v2a2 2 0 01-2 2H6a2 2 0 01-2-2v-2a2 2 0 000-4z'],
    permission: 'tickets.create',
  },
  {
    to: '/assets',
    title: 'Activos',
    text: 'Busca un equipo por código, serie o ubicación.',
    icon: ['M12 3l8 4.5v9L12 21l-8-4.5v-9L12 3z', 'M12 12l8-4.5M12 12v9M12 12L4 7.5'],
    permission: 'assets.view',
  },
  {
    to: '/inventory',
    title: 'Levantamiento físico',
    text: 'Abre un conteo y escanea los equipos de un área.',
    icon: ['M9 4h6v3H9z', 'M7 5H5v16h14V5h-2', 'M8.5 13l2.5 2.5L16 10.5'],
    permission: 'inventory.manage',
  },
  {
    to: '/maintenance',
    title: 'Mantenimiento',
    text: 'Preventivos por vencer y bitácora.',
    icon: ['M12 12a3 3 0 100-6 3 3 0 000 6z', 'M12 2v3M12 19v3M2 12h3M19 12h3'],
    permission: 'maintenance.view',
  },
  {
    to: '/incidents',
    title: 'Incidentes',
    text: 'Fallas técnicas abiertas sobre los equipos.',
    icon: ['M12 4L2.5 20h19L12 4z', 'M12 10v4M12 17v.3'],
    permission: 'incidents.view',
  },
]

const shortcuts = computed(() =>
  SHORTCUTS.filter((s) => hasPermission(s.permission)).map((s) =>
    s.to === '/tickets' && !hasPermission('tickets.manage') ? { ...s, text: 'Sigue tus solicitudes y responde al técnico.' } : s,
  ),
)
// El título nombra el contexto (qué y cuándo), no saluda: "Inventario, diciembre de 2026".
const period = new Intl.DateTimeFormat('es-MX', { month: 'long', year: 'numeric' }).format(new Date())
</script>

<template>
  <UiBasePage class="space-y-8">
    <header>
      <!-- Quien solo pide ayuda no administra inventario: su inicio es la mesa de ayuda. -->
      <h1 class="font-display text-3xl font-medium text-foreground text-balance">
        {{ hasPermission('assets.view') ? 'Inventario' : 'Mesa de ayuda' }}, {{ period }}
      </h1>
      <p class="mt-1 text-sm text-muted-foreground">
        {{ session?.firstName ?? session?.username }}<template v-if="session?.roleName">, {{ session.roleName }}</template>
      </p>
    </header>

    <component :is="hasPermission('dashboard.view') ? DashboardMetrics : 'div'">
      <nav aria-labelledby="accesos">
        <h2 id="accesos" class="font-display text-lg font-semibold text-foreground">¿Qué necesitas hacer?</h2>
        <ul class="mt-3 grid gap-2 sm:grid-cols-2">
          <li v-for="(s, i) in shortcuts" :key="s.to">
            <RouterLink
              :to="s.to"
              :class="[
                'flex h-full items-start gap-3 rounded-lg p-3 transition-colors duration-150',
                i === 0 ? 'bg-accent text-on-accent hover:bg-accent-hover' : 'bg-card ring-1 ring-border hover:ring-accent',
              ]"
            >
              <span :class="['mt-0.5', i === 0 ? '' : 'text-accent-ink']"><NavIcon :paths="s.icon" /></span>
              <span>
                <span :class="['block font-semibold', i === 0 ? '' : 'text-foreground']">{{ s.title }}</span>
                <span :class="['mt-0.5 block text-sm leading-snug', i === 0 ? 'text-on-accent/90' : 'text-muted-foreground']">{{ s.text }}</span>
              </span>
            </RouterLink>
          </li>
        </ul>
      </nav>
    </component>

    <DashboardHistory v-if="hasPermission('dashboard.view')" />
  </UiBasePage>
</template>
