// Roles y permisos (spec: README.md de este módulo).

export interface Role {
  roleId: number
  code: string
  name: string
  description: string | null
  permissions: string[]
  // Versión del rol para la concurrencia optimista: va como expectedVersion al guardar permisos.
  version: number
}

export interface Permission {
  code: string
  name: string
  description: string | null
  module: string
}
