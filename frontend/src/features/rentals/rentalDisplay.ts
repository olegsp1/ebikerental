import type {
  RentalDeal,
  RentalDealStatus,
  RentalDocumentStatus,
  RentalPaymentStatus,
} from '../../types/rental'

export const dealStatusLabels: Record<string, string> = {
  active: 'Активна',
  finished: 'Завершена',
  completed: 'Завершена',
  cancelled: 'Отменена',
  disputed: 'Спорная',
}

export const paymentStatusLabels: Record<string, string> = {
  pending: 'Ожидает оплаты',
  succeeded: 'Оплачено',
  failed: 'Платёж не прошёл',
  missing: 'Ожидает подписания документов',
}

export const penaltyStatusLabels: Record<string, string> = {
  accruing: 'Начисляется',
  none: 'Не оплачена',
  pending: 'Ожидает оплаты',
  succeeded: 'Оплачено',
  failed: 'Платёж не прошёл',
}

export function penaltyStatusLabel(status: string): string {
  return penaltyStatusLabels[status] ?? status
}

export const documentStatusLabels: Record<string, string> = {
  draft: 'Черновик',
  pending: 'Ожидает подписания',
  signed: 'Подписан',
  expired: 'Истёк',
  cancelled: 'Отменён',
  missing: 'Нет документа',
}

export const dealStatusSortOrder: Record<string, number> = {
  active: 0,
  disputed: 1,
  finished: 2,
  completed: 2,
  cancelled: 3,
}

export function sortRentalDealsByStatus(deals: RentalDeal[]): RentalDeal[] {
  return [...deals].sort((left, right) => {
    const statusDiff =
      (dealStatusSortOrder[left.status] ?? Number.MAX_SAFE_INTEGER) -
      (dealStatusSortOrder[right.status] ?? Number.MAX_SAFE_INTEGER)

    if (statusDiff !== 0) {
      return statusDiff
    }

    return Date.parse(right.createdAt) - Date.parse(left.createdAt)
  })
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

export function signingStatusLabel(deal: RentalDeal): string {
  if (deal.parentalConsentRequired && !deal.parentalConsentSigned) {
    if (deal.parentalConsentStatus === 'pending') {
      return 'Ожидает подписания согласия законного представителя'
    }
    if (
      deal.parentalConsentStatus === 'cancelled' ||
      deal.parentalConsentStatus === 'expired'
    ) {
      return 'Согласие законного представителя отменено или истекло'
    }
    return 'Согласие законного представителя не отправлено'
  }

  const statuses = [deal.documentStatus, deal.handoverDocumentStatus ?? 'missing']
  if (statuses.every((status) => status === 'signed')) {
    return 'Договор и акт подписаны'
  }

  if (statuses.some((status) => status === 'cancelled' || status === 'expired')) {
    return 'Подписание отменено или истекло'
  }

  if (
    deal.documentStatus === 'signed' &&
    deal.handoverDocumentStatus === 'pending'
  ) {
    return 'Ожидает подписания акта приёма-передачи'
  }

  if (statuses.some((status) => status === 'pending')) {
    return 'Ожидает подписания документов'
  }

  if (statuses.every((status) => status === 'draft' || status === 'missing')) {
    return 'Документы не отправлены'
  }

  return 'Документы готовятся'
}

export function signingStatusKey(deal: RentalDeal): string {
  if (deal.parentalConsentRequired && !deal.parentalConsentSigned) {
    if (deal.parentalConsentStatus === 'pending') {
      return 'pending'
    }
    if (
      deal.parentalConsentStatus === 'cancelled' ||
      deal.parentalConsentStatus === 'expired'
    ) {
      return 'cancelled'
    }
    return 'draft'
  }

  const statuses = [deal.documentStatus, deal.handoverDocumentStatus ?? 'missing']
  if (statuses.every((status) => status === 'signed')) {
    return 'signed'
  }

  if (statuses.some((status) => status === 'cancelled' || status === 'expired')) {
    return 'cancelled'
  }

  if (statuses.some((status) => status === 'pending')) {
    return 'pending'
  }

  return 'draft'
}

export function returnStatusLabel(deal: RentalDeal): string {
  if (!deal.returnDocumentStatus) {
    return 'Акт возврата не создан'
  }

  return documentStatusLabel(deal.returnDocumentStatus)
}

export function isReturnActPending(deal: RentalDeal): boolean {
  return deal.status === 'active' && deal.returnDocumentStatus === 'pending'
}

export function paymentMethodLabel(method: string | null | undefined): string {
  return method === 'sbp' ? 'СБП' : 'Банковская карта'
}

export function recurringStatusLabel(deal: RentalDeal): string {
  const isSbp = deal.paymentMethod === 'sbp'

  if (isReturnActPending(deal)) {
    return 'Автопродление приостановлено до подписания акта возврата'
  }

  if (deal.cardLinked) {
    if (isSbp) {
      return 'Счёт СБП привязан · автопродление включено'
    }

    return deal.cardMask
      ? `Карта ${deal.cardMask} · автопродление включено`
      : 'Карта привязана · автопродление включено'
  }

  if (deal.status !== 'active') {
    return 'Автопродление остановлено'
  }

  if (deal.linkMethodOnNextPayment) {
    return isSbp
      ? 'Следующая оплата привяжет счёт СБП для автопродления'
      : 'Следующая оплата привяжет карту для автопродления'
  }

  if (deal.paymentStatus === 'pending') {
    return isSbp
      ? 'Ожидает оплаты и привязки счёта для автопродления'
      : 'Ожидает оплаты и привязки карты'
  }

  return isSbp
    ? 'Счёт СБП для автопродления не привязан'
    : 'Карта для автопродления не привязана'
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

export function formatTimeOnly(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const match = /^(\d{2}):(\d{2})/.exec(value)
  return match ? `${match[1]}:${match[2]}` : value
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('ru-RU')
}

export function todayIsoDate(): string {
  const now = new Date()
  const year = now.getFullYear()
  const month = String(now.getMonth() + 1).padStart(2, '0')
  const day = String(now.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

export function currentTimeValue(): string {
  const now = new Date()
  const hours = String(now.getHours()).padStart(2, '0')
  const minutes = String(now.getMinutes()).padStart(2, '0')
  return `${hours}:${minutes}`
}
