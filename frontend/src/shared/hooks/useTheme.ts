import { ref } from 'vue'
import { isDark, parseMode, THEME_KEY, type ThemeMode } from '../utils/theme'

// Tema global: Automático (sigue prefers-color-scheme en vivo) / Claro / Oscuro, guardado en localStorage.
// index.html aplica la clase antes de pintar; aquí solo se mantiene sincronizada.
const media = window.matchMedia('(prefers-color-scheme: dark)')

function stored(): ThemeMode {
  try {
    return parseMode(localStorage.getItem(THEME_KEY))
  } catch {
    return 'auto'
  }
}

const mode = ref<ThemeMode>(stored())

function apply() {
  const dark = isDark(mode.value, media.matches)
  document.documentElement.classList.toggle('dark', dark)
  document.documentElement.style.colorScheme = dark ? 'dark' : 'light'
}

media.addEventListener('change', apply)
apply()

export function useTheme() {
  function setMode(next: ThemeMode) {
    mode.value = next
    try {
      localStorage.setItem(THEME_KEY, next)
    } catch {
      // Sin almacenamiento (modo privado): el cambio vale solo para esta sesión.
    }
    apply()
  }
  return { mode, setMode }
}
