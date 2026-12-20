import { api } from './client'
import type { AdminUser } from '../types/document'
import type {
  SavePassportDataPayload,
  UserPassportProfile,
} from '../types/passport'

export const passportApi = {
  searchUsers: (search: string) => {
    const query = search.trim()
    return api.get<AdminUser[]>(
      `/admin/users${query ? `?search=${encodeURIComponent(query)}` : ''}`,
    )
  },
  getForUser: (userId: string) =>
    api.get<UserPassportProfile>(`/admin/users/${userId}/passport`),
  save: (userId: string, payload: SavePassportDataPayload) =>
    api.put<UserPassportProfile>(`/admin/users/${userId}/passport`, payload),
}
