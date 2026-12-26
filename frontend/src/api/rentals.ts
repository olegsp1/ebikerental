import { api } from './client'
import type {
  CreateRentalDealPayload,
  FinishRentalDealPayload,
  RentalDeal,
} from '../types/rental'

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
  retryPayment: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/retry-payment`, {}),
  finish: (id: string, payload: FinishRentalDealPayload) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/finish`, payload),
  myDeals: () => api.get<RentalDeal[]>('/account/rental-deals'),
  retryMyPayment: (id: string) =>
    api.post<RentalDeal>(`/account/rental-deals/${id}/retry-payment`, {}),
}
