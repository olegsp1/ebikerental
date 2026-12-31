import type { AdminPaymentType } from '../../types/payment'

export const paymentTypeLabels: Record<string, string> = {
  rental: 'Аренда',
  renewal: 'Продление',
  deposit_hold: 'Залог (удержание)',
  deposit_release: 'Залог (возврат)',
  refund: 'Возврат',
  penalty: 'Неустойка',
}

export function paymentTypeLabel(paymentType: AdminPaymentType): string {
  return paymentTypeLabels[paymentType] ?? paymentType
}

const moscowDateTimeFormatter = new Intl.DateTimeFormat('ru-RU', {
  timeZone: 'Europe/Moscow',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hourCycle: 'h23',
})

export function formatExactMoscowDateTime(
  value: string | null | undefined,
): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  if (Number.isNaN(date.getTime())) {
    return value
  }

  const parts = moscowDateTimeFormatter.formatToParts(date)
  const part = (type: string) =>
    parts.find((item) => item.type === type)?.value ?? ''

  return `${part('day')}.${part('month')}.${part('year')} ${part('hour')}:${part('minute')}:${part('second')}`
}

export function receiptKindLabel(contentType: string | null | undefined): string {
  if (!contentType) {
    return ''
  }

  if (contentType === 'application/pdf') {
    return 'PDF'
  }

  if (contentType.startsWith('image/')) {
    return 'изображение'
  }

  return contentType
}
