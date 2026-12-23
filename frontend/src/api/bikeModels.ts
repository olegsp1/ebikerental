import { api } from './client'
import type { BikeModel, SaveBikeModelPayload } from '../types/bikeModel'

export const bikeModelsApi = {
  list: () => api.get<BikeModel[]>('/admin/bike-models'),
  create: (payload: SaveBikeModelPayload) =>
    api.post<BikeModel>('/admin/bike-models', payload),
  update: (id: string, payload: SaveBikeModelPayload) =>
    api.put<BikeModel>(`/admin/bike-models/${id}`, payload),
  remove: (id: string) => api.delete<void>(`/admin/bike-models/${id}`),
}
