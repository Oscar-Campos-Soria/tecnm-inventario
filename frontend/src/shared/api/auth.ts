import { http } from './http'
import type { AuthSession } from './http'

// Endpoints de sesión (backend/Features/Auth). Las cookies las pone y
// borra el servidor; aquí solo se lee el perfil que devuelven. La entrada es solo por LoginControl.

export const authApi = {
  me(): Promise<AuthSession> {
    return http.get<AuthSession>('/api/auth/me')
  },
  logout(): Promise<void> {
    return http.post<void>('/api/auth/logout')
  },
  // centralLoginUrl: portal de LoginControl (login central TecNM); null si no está configurado.
  // devLogins: entradas de prueba del simulador de LoginControl (solo Development con DevStub); null en cualquier otro caso.
  providers(): Promise<{ centralLoginUrl: string | null; devLogins: { label: string; email: string }[] | null }> {
    return http.get('/api/auth/providers')
  },
}
