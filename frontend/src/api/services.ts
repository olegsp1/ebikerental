import { api } from './client'
import type { ServicesOverview } from '../types/service'

export const servicesApi = {
  getOverview: () => api.get<ServicesOverview>('/admin/services'),
}
