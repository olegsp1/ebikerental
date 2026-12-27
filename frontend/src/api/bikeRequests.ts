import { api } from './client'
import type { BikeRequest } from '../types/bikeRequest'

export const bikeRequestsApi = {
  create: (bikeId: string, days: number) =>
    api.post<BikeRequest>('/account/bike-requests', { bikeId, days }),
  list: () => api.get<BikeRequest[]>('/admin/bike-requests'),
  remove: (id: string) => api.delete<void>(`/admin/bike-requests/${id}`),
}
