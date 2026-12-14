import type { AdminRole } from './auth'

export type AdminStatus = 'active' | 'blocked'

export interface AdminAccount {
  id: string
  login: string
  role: AdminRole
  status: AdminStatus
  createdAt: string
  lastLoginAt: string | null
}
