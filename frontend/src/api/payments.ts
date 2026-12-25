import { api } from './client'
import type { AdminPayment } from '../types/payment'

export const paymentsApi = {
  list: () => api.get<AdminPayment[]>('/admin/payments'),
  uploadReceipt: (paymentId: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return api.postForm<AdminPayment>(
      `/admin/payments/${paymentId}/receipt`,
      form,
    )
  },
  sendReceipt: (paymentId: string) =>
    api.post<AdminPayment>(`/admin/payments/${paymentId}/send-receipt`, {}),
  downloadReceipt: (paymentId: string) =>
    api.getBlob(`/admin/payments/${paymentId}/receipt`),
}
