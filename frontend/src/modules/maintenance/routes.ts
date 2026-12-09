import type { RouteRecordRaw } from 'vue-router'

const routes: RouteRecordRaw[] = [
  {
    path: '/maintenance',
    name: 'maintenance',
    component: () => import('./views/MaintenancePage.vue'),
    meta: {
      permission: 'maintenance.view',
      nav: {
        label: 'Mantenimiento',
        group: 'Soporte',
        order: 45,
        permission: 'maintenance.view',
        icon: ['M12 12a3 3 0 100-6 3 3 0 000 6z', 'M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9L7 7M17 17l2.1 2.1M19.1 4.9L17 7M7 17l-2.1 2.1'],
      },
    },
  },
  {
    // Detalle (sin entrada en el menú).
    path: '/maintenance/:maintenanceId',
    name: 'maintenance-detail',
    component: () => import('./views/MaintenanceDetailPage.vue'),
    meta: { permission: 'maintenance.view', title: 'Mantenimiento' },
  },
]

export default routes
