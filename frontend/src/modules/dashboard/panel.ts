// Lógica pura del Panel de operación (sin Vue ni DOM: se prueba con node --test).

/** "hace 5 s", "hace 3 min", "hace 2 h" desde la última actualización. */
export function timeAgo(from: number, now: number): string {
  const s = Math.max(0, Math.round((now - from) / 1000))
  if (s < 10) return 'justo ahora'
  if (s < 60) return `hace ${s} s`
  const m = Math.floor(s / 60)
  if (m < 60) return `hace ${m} min`
  return `hace ${Math.floor(m / 60)} h`
}

/** Horas promedio en lenguaje corto: "45 min", "3.5 h", "2.1 días". null -> "—". */
export function formatHours(hours: number | null): string {
  if (hours === null || !Number.isFinite(hours)) return '—'
  if (hours < 1) return `${Math.max(1, Math.round(hours * 60))} min`
  if (hours < 48) return `${Number(hours.toFixed(1))} h`
  return `${Number((hours / 24).toFixed(1))} días`
}

/** Antigüedad de un ticket: "3 d", "5 h", "20 min". */
export function ageLabel(iso: string, now: number): string {
  const min = Math.max(0, Math.round((now - new Date(iso).getTime()) / 60000))
  if (min < 60) return `${min} min`
  if (min < 60 * 48) return `${Math.floor(min / 60)} h`
  return `${Math.floor(min / 1440)} d`
}

/** Ancho relativo (%) de una barra frente al mayor de la lista; mínimo 2 % si hay dato. */
export function barPercent(count: number, max: number): number {
  if (count <= 0 || max <= 0) return 0
  return Math.max(2, Math.round((count / max) * 100))
}

export interface TrendPoint {
  date: string
  created: number
  closed: number
}

/** Puntos "x,y" de una serie para un SVG; y crece hacia abajo, top = valor máximo del eje. */
export function linePoints(values: number[], width: number, height: number, top: number): string {
  if (values.length === 0) return ''
  const step = values.length > 1 ? width / (values.length - 1) : 0
  return values
    .map((v, i) => `${+(i * step).toFixed(1)},${+(height - (Math.min(v, top) / (top || 1)) * height).toFixed(1)}`)
    .join(' ')
}

/** "2026-12-08" -> "8 dic". */
export function dayLabel(date: string): string {
  const MONTHS = ['ene', 'feb', 'mar', 'abr', 'may', 'jun', 'jul', 'ago', 'sep', 'oct', 'nov', 'dic']
  const [, m, d] = date.split('-')
  return `${Number(d)} ${MONTHS[Number(m) - 1] ?? ''}`.trim()
}

export function trendTotals(points: TrendPoint[]): { created: number; closed: number } {
  return points.reduce((t, p) => ({ created: t.created + p.created, closed: t.closed + p.closed }), { created: 0, closed: 0 })
}
