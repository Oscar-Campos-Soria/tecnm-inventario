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

/** Interruptor: lo contrario de lo que se ve ahora (desde automático, el primer clic siempre cambia la pantalla). */
export function toggledMode(mode: ThemeMode, systemDark: boolean): ThemeMode {
  return isDark(mode, systemDark) ? 'light' : 'dark'
}
