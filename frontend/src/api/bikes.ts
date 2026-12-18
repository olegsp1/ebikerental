import { api } from './client'
import type { Bike, BikePhoto, BikeStatus, CreateBikePayload } from '../types/bike'

export const bikesApi = {
  listAvailable: () => api.get<Bike[]>('/bikes'),
  listCatalog: () => api.get<Bike[]>('/bikes?includeUnavailable=true'),
  get: (id: string) => api.get<Bike>(`/bikes/${id}`),
  listAll: () => api.get<Bike[]>('/admin/bikes'),
  create: (payload: CreateBikePayload) => api.post<Bike>('/admin/bikes', payload),
  update: (id: string, payload: CreateBikePayload) =>
    api.put<Bike>(`/admin/bikes/${id}`, payload),
  updateStatus: (id: string, status: BikeStatus) =>
    api.patch<Bike>(`/admin/bikes/${id}/status`, { status }),
  remove: (id: string) => api.delete<void>(`/admin/bikes/${id}`),
  uploadPhoto: (bikeId: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return api.postForm<BikePhoto>(`/admin/bikes/${bikeId}/photos`, form)
  },
  deletePhoto: (bikeId: string, photoId: string) =>
    api.delete<void>(`/admin/bikes/${bikeId}/photos/${photoId}`),
}
