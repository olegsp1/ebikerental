import { api } from './client'
import type { AdminAccount } from '../types/admin'

export const adminsApi = {
  list: () => api.get<AdminAccount[]>('/admin/admins'),
  create: (login: string, password: string) =>
    api.post<AdminAccount>('/admin/admins', { login, password }),
}
