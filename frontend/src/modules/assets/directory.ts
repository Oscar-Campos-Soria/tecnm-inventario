// Tipos mínimos locales: types.ts arrastra imports sin extensión que el tsconfig de specs rechaza.
interface DirectoryEntry {
  centralUserId: string
  fullName: string
  localUserId: number | null
}
interface ImportResult {
  userId: number
  fullName: string
  created: boolean
}

export interface ResolvedDirectoryUser {
  userId: number
  fullName: string
  created: boolean
}

// Con alta local previa usa ese id directo; si no, da de alta en LoginControl vía import.
export async function resolveDirectoryUser(
  entry: DirectoryEntry,
  importUser: (centralUserId: string) => Promise<ImportResult>,
): Promise<ResolvedDirectoryUser> {
  if (entry.localUserId != null) return { userId: entry.localUserId, fullName: entry.fullName, created: false }
  const r = await importUser(entry.centralUserId)
  return { userId: r.userId, fullName: r.fullName, created: r.created }
}
