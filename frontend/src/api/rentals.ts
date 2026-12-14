import { api } from './client'
import type { CreateRentalDealPayload, RentalDeal } from '../types/rental'

export const rentalsApi = {
  list: () => api.get<RentalDeal[]>('/admin/rental-deals'),
  create: (payload: CreateRentalDealPayload) =>
    api.post<RentalDeal>('/admin/rental-deals', payload),
  refresh: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/refresh`, {}),
  cancel: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/cancel`, {}),
  confirmPayment: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/confirm`, {}),
  submitContract: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/submit`, {}),
  replaceContract: (id: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return api.putForm<RentalDeal>(`/admin/rental-deals/${id}/contract`, form)
  },
  myDeals: () => api.get<RentalDeal[]>('/account/rental-deals'),
}
