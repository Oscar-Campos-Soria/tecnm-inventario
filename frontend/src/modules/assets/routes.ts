import type { RouteRecordRaw } from 'vue-router'
import { http } from '../../shared/api/http'

const routes: RouteRecordRaw[] = [
  {
    path: '/assets',
    name: 'assets',
    component: () => import('./views/AssetsPage.vue'),
    meta: {
      nav: {
        label: 'Activos',
        group: 'Equipos',
        order: 20,
        permission: 'assets.view',
        icon: ['M12 3l8 4.5v9L12 21l-8-4.5v-9L12 3z', 'M12 12l8-4.5M12 12v9M12 12L4 7.5'],
      },
    },
  },
  {
    // Equipos a cargo del usuario; para quien no ve el inventario completo (usuario general).
    path: '/my-assets',
    name: 'my-assets',
    component: () => import('./views/MyAssetsPage.vue'),
    meta: {
      nav: {
        label: 'Mis equipos',
        group: 'Equipos',
        order: 20,
        hideWithPermission: 'assets.view',
        // Solo cuando ya tiene algún equipo asignado.
        showIf: () => http.get<unknown[]>('/api/assets/mine').then((mine) => mine.length > 0),
        icon: ['M4 5h16v10H4z', 'M8 19h8', 'M12 15v4'],
      },
    },
  },
  {
    path: '/assets/:assetId',
    name: 'asset-detail',
    component: () => import('./views/AssetDetailPage.vue'),
    meta: { title: 'Activo' },
  },
]

export default routes
