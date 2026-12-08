// Lógica pura del tema (sin Vue ni DOM: se prueba con node --test). useTheme la conecta al navegador.
export type ThemeMode = 'auto' | 'light' | 'dark'

export const THEME_KEY = 'tecnm-theme'

export function parseMode(raw: string | null | undefined): ThemeMode {
  return raw === 'light' || raw === 'dark' ? raw : 'auto'
}

/** ¿Debe estar activa la clase .dark? En automático manda la preferencia del sistema. */
export function isDark(mode: ThemeMode, systemDark: boolean): boolean {
  return mode === 'dark' || (mode === 'auto' && systemDark)
}

/** Siguiente modo del selector: Automático -> Claro -> Oscuro. */
export function nextMode(mode: ThemeMode): ThemeMode {
  return mode === 'auto' ? 'light' : mode === 'light' ? 'dark' : 'auto'
}
