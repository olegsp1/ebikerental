import { api } from './client'
import type {
  CreateRentalDealPayload,
  FinishRentalDealPayload,
  RentalDeal,
  UpdateRentalNextPaymentPayload,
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
  createPenaltyPayment: (id: string) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/penalty-payment`, {}),
  updateNextPayment: (id: string, payload: UpdateRentalNextPaymentPayload) =>
    api.patch<RentalDeal>(`/admin/rental-deals/${id}/next-payment`, payload),
  finish: (id: string, payload: FinishRentalDealPayload) =>
    api.post<RentalDeal>(`/admin/rental-deals/${id}/finish`, payload),
  myDeals: () => api.get<RentalDeal[]>('/account/rental-deals'),
  retryMyPayment: (id: string) =>
    api.post<RentalDeal>(`/account/rental-deals/${id}/retry-payment`, {}),
  createMyPenaltyPayment: (id: string) =>
    api.post<RentalDeal>(`/account/rental-deals/${id}/penalty-payment`, {}),
}
