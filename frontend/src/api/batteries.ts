import { api } from './client'
import type { Battery, SaveBatteryPayload } from '../types/battery'

export const batteriesApi = {
  list: (activeOnly = false) =>
    api.get<Battery[]>(`/admin/batteries${activeOnly ? '?activeOnly=true' : ''}`),
  create: (payload: SaveBatteryPayload) =>
    api.post<Battery>('/admin/batteries', payload),
  update: (id: string, payload: SaveBatteryPayload) =>
    api.put<Battery>(`/admin/batteries/${id}`, payload),
  remove: (id: string) => api.delete<void>(`/admin/batteries/${id}`),
}
