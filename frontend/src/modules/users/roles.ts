import type { AssignableRole, UserAccount } from './types.ts'

// Lógica pura de la pantalla Usuarios (sin fetch ni DOM: se prueba con node --test).

export const ASSIGNABLE_ROLES: readonly AssignableRole[] = ['TECNICO', 'USUARIO_GENERAL']

const LABELS: Record<string, string> = {
  ADMIN: 'Administrador por configuración',
  TECNICO: 'Técnico',
  USUARIO_GENERAL: 'Usuario general',
}

const WHAT_CHANGES: Record<AssignableRole, string> = {
  TECNICO: 'Podrá ver y atender todos los tickets, incidentes y mantenimientos.',
  USUARIO_GENERAL: 'Verá solo sus propios tickets y sus equipos asignados.',
}

export function roleLabel(code: string): string {
  return LABELS[code] ?? code
}

/** Opciones del selector; vacío cuando la cuenta no admite cambio (ADMIN o la propia). */
export function roleOptionsFor(account: UserAccount): { value: AssignableRole; label: string }[] {
  if (!account.canAssignRole) return []
  return ASSIGNABLE_ROLES.map((value) => ({ value, label: roleLabel(value) }))
}

export function confirmRoleChange(account: UserAccount, role: AssignableRole): string {
  return `¿Cambiar a ${account.fullName} de ${roleLabel(account.roleCode)} a ${roleLabel(role)}? ${WHAT_CHANGES[role]} `
    + 'Su sesión abierta se renovará con el rol nuevo.'
}
