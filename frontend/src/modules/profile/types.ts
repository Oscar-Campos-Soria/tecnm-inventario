// GET /api/auth/profile (cualquier usuario con sesión).

export interface Profile {
  userId: number
  username: string
  email: string
  firstName: string
  lastName: string
  roleName: string
}

// POST /api/cli/codes (solo ADMIN): el código se muestra una sola vez.
export interface CliCode {
  code: string
  expiresAt: string
}
