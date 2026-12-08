import { computed, ref } from 'vue'
import { isDark, parseMode, THEME_KEY, toggledMode, type ThemeMode } from '../utils/theme'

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
const systemDark = ref(media.matches)
const dark = computed(() => isDark(mode.value, systemDark.value))

function apply() {
  document.documentElement.classList.toggle('dark', dark.value)
  document.documentElement.style.colorScheme = dark.value ? 'dark' : 'light'
}

media.addEventListener('change', () => {
  systemDark.value = media.matches
  apply()
})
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
  const toggle = () => setMode(toggledMode(mode.value, systemDark.value))
  return { mode, dark, setMode, toggle }
}
