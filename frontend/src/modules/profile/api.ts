import { http } from '../../shared/api/http'
import type { CliCode, Profile } from './types'

export const profileApi = {
  get: () => http.get<Profile>('/api/auth/profile'),
  createCliCode: () => http.post<CliCode>('/api/cli/codes'),
}
