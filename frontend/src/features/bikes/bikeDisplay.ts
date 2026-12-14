import type { BikeStatus } from '../../types/bike'

export const statusLabels: Record<BikeStatus, string> = {
  available: 'Доступен',
  rented: 'В аренде',
  service: 'На обслуживании',
  lost: 'Утерян',
  retired: 'Списан',
}

const rubles = new Intl.NumberFormat('ru-RU', {
  style: 'currency',
  currency: 'RUB',
  maximumFractionDigits: 0,
})

export function formatRubles(kopecks: number): string {
  return rubles.format(kopecks / 100)
}
