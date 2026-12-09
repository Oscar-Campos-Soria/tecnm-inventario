import type { RouteRecordRaw } from 'vue-router'

const routes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'dashboard',
    component: () => import('./pages/DashboardPage.vue'),
    meta: {
      nav: {
        label: 'Inicio',
        order: 10,
        // Inicio con accesos según el rol: lo ven todos.
        icon: ['M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z'],
      },
    },
  },
  {
    path: '/panel',
    name: 'panel',
    component: () => import('./pages/PanelPage.vue'),
    meta: {
      permission: 'dashboard.view',
      nav: {
        label: 'Indicadores',
        order: 11,
        permission: 'dashboard.view',
        icon: ['M4 20V10M10 20V4M16 20v-7M22 20H2'],
      },
    },
  },
]

export default routes
