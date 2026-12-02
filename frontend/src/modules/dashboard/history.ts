// Lógica pura de las gráficas del panel (sin Vue ni DOM: se prueba con node --test).

const MONTHS = ['ene', 'feb', 'mar', 'abr', 'may', 'jun', 'jul', 'ago', 'sep', 'oct', 'nov', 'dic']

/** "2026-11" -> "nov"; con año -> "nov 2026". */
export function monthLabel(month: string, withYear = false): string {
  const [year, m] = month.split('-')
  const name = MONTHS[Number(m) - 1] ?? month
  return withYear ? `${name} ${year}` : name
}

/** Tope del eje "redondo" (1, 2, 5 × 10^n) y su paso, para 2 divisiones: 0, mitad, tope. */
export function niceScale(max: number): { top: number; ticks: number[] } {
  if (max <= 0) return { top: 4, ticks: [0, 2, 4] }
  const half = max / 2
  const magnitude = 10 ** Math.floor(Math.log10(half))
  const step = [1, 2, 5, 10].map((f) => f * magnitude).find((s) => s >= half) ?? 10 * magnitude
  const rounded = Math.max(1, Math.ceil(step))
  return { top: rounded * 2, ticks: [0, rounded, rounded * 2] }
}
