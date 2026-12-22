import { useQuery } from '@tanstack/react-query'
import { rentalsApi } from '../../api/rentals'
import { formatRubles } from '../bikes/bikeDisplay'
import { RentalPaymentPanel } from './RentalPaymentPanel'
import {
  customerContractStatusLabel,
  dealStatusLabel,
  formatDateOnly,
  statusBadgeClass,
} from './rentalDisplay'

export function AccountRentalsSection() {
  const dealsQuery = useQuery({
    queryKey: ['my-rental-deals'],
    queryFn: rentalsApi.myDeals,
  })

  if (dealsQuery.isLoading) {
    return <p className="muted">Загрузка аренды…</p>
  }

  if (dealsQuery.isError) {
    return (
      <p className="error">
        Не удалось загрузить аренду:{' '}
        {dealsQuery.error instanceof Error
          ? dealsQuery.error.message
          : 'неизвестная ошибка'}
      </p>
    )
  }

  if (!dealsQuery.data || dealsQuery.data.length === 0) {
    return (
      <p className="muted">
        Активной аренды пока нет. Менеджер оформит договор и пришлёт ссылку на оплату.
      </p>
    )
  }

  return (
    <div className="rental-deal-list">
      {dealsQuery.data.map((deal) => (
        <article key={deal.id} className="rental-deal-row rental-deal-row--account">
          <div className="rental-deal-row__info">
            <strong>
              {deal.bikeName} · инв. № {deal.bikeInventoryNo}
            </strong>
            <span className="muted">
              {formatDateOnly(deal.periodStart)} — {formatDateOnly(deal.periodEnd)} ·{' '}
              {deal.days} сут. · {formatRubles(deal.amountKop)}
            </span>
            {deal.batteries.length > 0 && (
              <span className="muted">
                Аккумуляторы:{' '}
                {deal.batteries
                  .map((battery) => `${battery.brand} ${battery.model}`)
                  .join(', ')}
              </span>
            )}
            <span className="muted">
              Сделка:{' '}
              <span className={statusBadgeClass(deal.status)}>
                {dealStatusLabel(deal.status)}
              </span>{' '}
              · Договор:{' '}
              <span className={statusBadgeClass(deal.documentStatus)}>
                {customerContractStatusLabel(deal)}
              </span>
            </span>
          </div>

          <RentalPaymentPanel deal={deal} />
        </article>
      ))}
    </div>
  )
}
