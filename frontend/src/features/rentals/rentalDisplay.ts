import type {
  RentalDeal,
  RentalDealStatus,
  RentalDocumentStatus,
  RentalPaymentStatus,
} from '../../types/rental'

export const dealStatusLabels: Record<string, string> = {
  active: 'Активна',
  completed: 'Завершена',
  cancelled: 'Отменена',
}

export const paymentStatusLabels: Record<string, string> = {
  pending: 'Ожидает оплаты',
  succeeded: 'Оплачено',
  failed: 'Платёж не прошёл',
  missing: 'Платёж не создан',
}

export const documentStatusLabels: Record<string, string> = {
  draft: 'Черновик',
  pending: 'Ожидает подписания',
  signed: 'Подписан',
  expired: 'Истёк',
  cancelled: 'Отменён',
}

export function dealStatusLabel(status: RentalDealStatus): string {
  return dealStatusLabels[status] ?? status
}

export function paymentStatusLabel(status: RentalPaymentStatus): string {
  return paymentStatusLabels[status] ?? status
}

export function documentStatusLabel(status: RentalDocumentStatus): string {
  return documentStatusLabels[status] ?? status
}

export function isAwaitingContractReview(deal: RentalDeal): boolean {
  return deal.paymentStatus === 'succeeded' && deal.documentStatus === 'draft'
}

export function adminContractStatusLabel(deal: RentalDeal): string {
  return isAwaitingContractReview(deal)
    ? 'Оплачено, ожидает проверки'
    : documentStatusLabel(deal.documentStatus)
}

export function adminContractStatusKey(deal: RentalDeal): string {
  return isAwaitingContractReview(deal) ? 'review' : deal.documentStatus
}

export function customerContractStatusLabel(deal: RentalDeal): string {
  return isAwaitingContractReview(deal)
    ? 'Оплачено, готовится к подписанию'
    : documentStatusLabel(deal.documentStatus)
}

export function statusBadgeClass(status: string): string {
  return `status-badge status-badge--${status}`
}

export function formatDateOnly(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  return match ? `${match[3]}.${match[2]}.${match[1]}` : value
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('ru-RU')
}

export function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10)
}
