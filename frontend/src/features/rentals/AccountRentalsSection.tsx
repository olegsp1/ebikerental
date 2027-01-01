import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { rentalsApi } from '../../api/rentals'
import { formatRubles } from '../bikes/bikeDisplay'
import { formatBatteryLabel } from '../batteries/batteryDisplay'
import { RentalPaymentPanel } from './RentalPaymentPanel'
import {
  dealStatusLabel,
  formatDateOnly,
  formatTimeOnly,
  returnStatusLabel,
  signingStatusKey,
  signingStatusLabel,
  statusBadgeClass,
} from './rentalDisplay'

export function AccountRentalsSection() {
  const queryClient = useQueryClient()
  const dealsQuery = useQuery({
    queryKey: ['my-rental-deals'],
    queryFn: rentalsApi.myDeals,
    refetchInterval: (query) =>
      query.state.data?.some(
        (deal) =>
          deal.penalty?.paymentStatus === 'pending' ||
          (deal.status === 'active' &&
            (deal.paymentStatus === 'pending' ||
              deal.paymentStatus === 'missing' ||
              deal.documentStatus === 'pending' ||
              deal.handoverDocumentStatus === 'pending' ||
              deal.parentalConsentStatus === 'pending' ||
              (deal.parentalConsentSigned &&
                (deal.documentStatus === 'draft' ||
                  deal.handoverDocumentStatus === 'draft')) ||
              deal.returnDocumentStatus === 'pending' ||
              (deal.paymentStatus === 'succeeded' && !deal.cardLinked))),
      )
        ? 5000
        : false,
  })

  const retryPaymentMutation = useMutation({
    mutationFn: rentalsApi.retryMyPayment,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['my-rental-deals'] })
    },
  })

  const penaltyPaymentMutation = useMutation({
    mutationFn: rentalsApi.createMyPenaltyPayment,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['my-rental-deals'] })
    },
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
        Активной аренды пока нет. Менеджер оформит сделку и пришлёт документы на
        подписание.
      </p>
    )
  }

  return (
    <div className="rental-deal-list">
      {(retryPaymentMutation.isError || penaltyPaymentMutation.isError) && (
        <p className="error">
          Не удалось создать ссылку на оплату:{' '}
          {(retryPaymentMutation.error ?? penaltyPaymentMutation.error) instanceof Error
            ? (retryPaymentMutation.error ?? penaltyPaymentMutation.error)!.message
            : 'неизвестная ошибка'}
        </p>
      )}
      {dealsQuery.data.map((deal) => (
        <article key={deal.id} className="rental-deal-row rental-deal-row--account">
          <div className="rental-deal-row__info">
            <strong>
              {deal.bikeName} · инв. № {deal.bikeInventoryNo}
            </strong>
            <span className="muted">
              Период аренды: {formatDateOnly(deal.rentalPeriodStart)} —{' '}
              {formatDateOnly(deal.rentalPeriodEnd)} · {deal.days} сут. ·{' '}
              {formatRubles(deal.amountKop)}
            </span>
            {deal.batteries.length > 0 && (
              <span className="muted">
                Аккумуляторы:{' '}
                {deal.batteries.map(formatBatteryLabel).join(', ')}
              </span>
            )}
            <span className="muted">
              Сделка:{' '}
              <span className={statusBadgeClass(deal.status)}>
                {dealStatusLabel(deal.status)}
              </span>{' '}
              · Документы:{' '}
              <span className={statusBadgeClass(signingStatusKey(deal))}>
                {signingStatusLabel(deal)}
              </span>
            </span>
            {deal.returnDocumentStatus && (
              <span className="muted">
                Возврат:{' '}
                {deal.actualReturnDate
                  ? `${formatDateOnly(deal.actualReturnDate)} ${formatTimeOnly(deal.actualReturnTime)}`
                  : '—'}{' '}
                ·{' '}
                <span className={statusBadgeClass(deal.returnDocumentStatus)}>
                  {returnStatusLabel(deal)}
                </span>
              </span>
            )}
          </div>

          <RentalPaymentPanel
            deal={deal}
            requireRecurringConsent
            onRetryPayment={() => retryPaymentMutation.mutate(deal.id)}
            retrying={
              retryPaymentMutation.isPending &&
              retryPaymentMutation.variables === deal.id
            }
            onPayPenalty={() => penaltyPaymentMutation.mutate(deal.id)}
            payingPenalty={
              penaltyPaymentMutation.isPending &&
              penaltyPaymentMutation.variables === deal.id
            }
          />
        </article>
      ))}
    </div>
  )
}
