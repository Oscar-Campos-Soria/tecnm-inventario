import { http } from '../../shared/api/http'
import type { AskResponse, MyAsset, AssistantStatus, Briefing, IncidentDraft, TicketDraft } from './types'
import { toCreatePayload } from './ticketWizard'

export const assistantApi = {
  status() {
    return http.get<AssistantStatus>('/api/assistant/status')
  },
  // Sin conversationId empieza una nueva; la respuesta trae el id para las de seguimiento.
  ask(question: string, conversationId: string | null) {
    return http.post<AskResponse>('/api/assistant/ask', { question, conversationId })
  },
  // Crea el borrador de proponer_ticket solo cuando el usuario lo confirma (mismo POST que la pantalla Tickets).
  createTicket(draft: TicketDraft) {
    return http.post<{ ticketId: number }>('/api/tickets', toCreatePayload(draft))
  },
  // Equipos asignados al usuario con sus datos (marca, modelo, serie, ubicación) para el ticket guiado.
  myAssets() {
    return http.get<MyAsset[]>('/api/assets/mine')
  },
  // Resumen para quien atiende tickets (tickets.manage); 403 para los demás.
  briefing() {
    return http.get<Briefing>('/api/assistant/briefing')
  },
  // Crea el borrador de proponer_incidente solo al confirmar (mismo POST que la pantalla Incidentes).
  createIncident(draft: IncidentDraft) {
    return http.post<{ incidentId: number }>('/api/incidents', {
      assetId: draft.activo_id,
      incidentTypeId: draft.tipo_id,
      incidentPriorityId: draft.prioridad_id,
      title: draft.titulo,
      description: draft.descripcion ?? undefined,
    })
  },
  end(conversationId: string) {
    return http.delete<void>(`/api/assistant/conversations/${conversationId}`)
  },
}
