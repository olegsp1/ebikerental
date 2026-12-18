import type { SignableDocumentStatus } from '../../types/document'

export const documentStatusLabels: Record<SignableDocumentStatus, string> = {
  draft: 'Черновик',
  pending: 'Ожидает подписания',
  signed: 'Подписан',
  expired: 'Истёк',
  cancelled: 'Отменён',
}

export function formatDocumentDate(value: string | null): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('ru-RU')
}
