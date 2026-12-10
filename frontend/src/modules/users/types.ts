export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** Rol que un ADMIN asigna desde la app. ADMIN nunca: sale de ADMIN_EMAILS en cada login. */
export type AssignableRole = 'TECNICO' | 'USUARIO_GENERAL'

/** GET /api/users/accounts (users.roles.assign). */
export interface UserAccount {
  userId: number
  username: string
  fullName: string
  email: string
  roleCode: string
  status: string
  version: number
  /** false en cuentas ADMIN (las gobierna ADMIN_EMAILS) y en la propia. */
  canAssignRole: boolean
}
