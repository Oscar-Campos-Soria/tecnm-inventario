import type { RouteRecordRaw } from 'vue-router'
import { http } from '../../shared/api/http'
import { useAuth } from '../../shared/hooks/useAuth'

const isStaff = () => useAuth().hasPermission('tickets.manage')
const count = (query: string) =>
  http.get<{ totalCount: number }>(`/api/tickets?${query}&pageSize=1`).then((page) => page.totalCount)

const routes: RouteRecordRaw[] = [
  {
    path: '/tickets',
    name: 'tickets',
    component: () => import('./pages/TicketsPage.vue'),
    meta: {
      nav: {
        label: 'Tickets',
        group: 'Soporte',
        // Lo usan todos los roles: segundo en el menú, después del panel.
        order: 15,
        permission: 'tickets.create',
        // Mesa de ayuda: abiertos sin técnico (lo que tiene que tomar). Quien pide ayuda: los suyos que
        // esperan algo de él, responderle al técnico o confirmar la solución (el servidor solo le cuenta los propios).
        badgeLabel: () => (isStaff() ? 'sin asignar' : 'esperan tu respuesta'),
        badge: () =>
          isStaff()
            ? count('unassigned=true&onlyOpen=true')
            : Promise.all([count('status=ESPERANDO_USUARIO'), count('status=RESUELTO')]).then(([a, b]) => a + b),
        icon: ['M4 7a2 2 0 012-2h12a2 2 0 012 2v2a2 2 0 000 4v2a2 2 0 01-2 2H6a2 2 0 01-2-2v-2a2 2 0 000-4z', 'M14 6v1.5M14 11.25v1.5M14 16.5V18'],
      },
    },
  },
  {
    path: '/tickets/:ticketId',
    name: 'ticket-detail',
    component: () => import('./pages/TicketDetailPage.vue'),
    meta: { title: 'Ticket' },
  },
]

export default routes
