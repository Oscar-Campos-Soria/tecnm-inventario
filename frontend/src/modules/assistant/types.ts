// Contratos de /api/assistant (backend/Features/Assistant).

export interface AssistantStatus {
  enabled: boolean
  // Combo configurado; el modelo real de cada respuesta viene en la respuesta.
  model?: string | null
  // Herramientas que el rol del usuario puede usar (para las sugerencias).
  tools: string[]
}

// Una consulta que hizo el asistente: qué buscó (en palabras), los datos que obtuvo o el error.
export interface AssistantStep {
  tool: string
  summary: string
  data: Record<string, unknown> | null
  error: string | null
}

// data.borrador de la herramienta proponer_ticket (nada se crea hasta que el usuario confirma).
export interface TicketDraft {
  categoria_id: number
  categoria: string
  titulo: string
  descripcion: string | null
  activo_id: number | null
  equipo: string | null
  // Solo los trae el ticket guiado de Tecsito.
  equipo_datos?: EquipmentData | null
  ubicacion_id?: number | null
  ubicacion?: string | null
  prioridad_id?: number | null
  prioridad?: string | null
}

// Datos del equipo tal como están en el inventario (o los que dio la persona si el equipo no está registrado).
export interface EquipmentData {
  inventario: string | null
  tipo: string | null
  marca: string | null
  modelo: string | null
  serie: string | null
  ubicacion: string | null
}

// Borrador de proponer_incidente (etapa 4); lo crea POST /api/incidents al confirmar.
export interface IncidentDraft {
  activo_id: number
  equipo: string
  tipo_id: number
  tipo: string
  prioridad_id: number
  prioridad: string
  titulo: string
  descripcion: string | null
}

export interface AskResponse {
  conversationId: string
  answer: string
  steps: AssistantStep[]
  // Modelo que respondió según el gateway; null si no lo informó.
  model?: string | null
  // Tokens de esta pregunta (0 si salió de caché). Pueden faltar con un backend viejo.
  tokens?: number
  fromCache?: boolean
}

// GET /api/assistant/briefing (quien atiende tickets).
export interface BriefingTicket {
  ticketId: number
  title: string
  requesterName: string
  createdAt: string
  version: number
  fromTecsito: boolean
}
export interface Briefing {
  unassigned: number
  fromTecsito: number
  latest: BriefingTicket[]
}

export interface ChatMessage {
  id: number
  role: 'user' | 'assistant'
  text: string
  steps: AssistantStep[]
  failed?: boolean
  // Aviso amable (p. ej. límite de preguntas por hora, 429); no es un error.
  notice?: boolean
  model?: string | null
  tokens?: number
  fromCache?: boolean
}

// GET /api/assets/mine (solo los campos que usa el ticket guiado).
export interface MyAsset {
  assetId: number
  inventoryCode: string
  assetTypeName: string
  manufacturerName: string | null
  modelName: string | null
  serialNumber: string | null
  locationName: string | null
}
