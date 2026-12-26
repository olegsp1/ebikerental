import { formatRubles } from '../bikes/bikeDisplay'
import {
  formatDateOnly,
  isReturnActPending,
  paymentStatusLabel,
  recurringStatusLabel,
  signingStatusKey,
  signingStatusLabel,
  statusBadgeClass,
} from './rentalDisplay'
import type { RentalDeal } from '../../types/rental'

interface RentalPaymentPanelProps {
  deal: RentalDeal
  onRetryPayment?: () => void
  retrying?: boolean
}

export function RentalPaymentPanel({
  deal,
  onRetryPayment,
  retrying = false,
}: RentalPaymentPanelProps) {
  const showPaymentLink =
    deal.paymentStatus === 'pending' && Boolean(deal.paymentUrl)
  const canRetryPayment =
    deal.paymentStatus === 'failed' &&
    deal.status === 'active' &&
    Boolean(onRetryPayment)

  return (
    <div className="rental-payment">
      <div className="rental-payment__info">
        <p className="eyebrow">Оплата и продление</p>
        <h3>
          {formatRubles(deal.amountKop)} · {deal.days} сут.
        </h3>
        <p className="muted">
          {deal.bikeName} · инв. № {deal.bikeInventoryNo}
        </p>
        {deal.batteries.length > 0 && (
          <p className="muted">
            Аккумуляторы:{' '}
            {deal.batteries
              .map((battery) => `${battery.brand} ${battery.model}`)
              .join(', ')}
          </p>
        )}
        <p className="muted">
          Период аренды: {formatDateOnly(deal.rentalPeriodStart)} —{' '}
          {formatDateOnly(deal.rentalPeriodEnd)}
        </p>
        <p className="muted">
          Текущий период оплаты: {formatDateOnly(deal.periodStart)} —{' '}
          {formatDateOnly(deal.periodEnd)}
        </p>
        <p>
          Подписание:{' '}
          <span className={statusBadgeClass(signingStatusKey(deal))}>
            {signingStatusLabel(deal)}
          </span>
        </p>
        <p>
          Статус оплаты:{' '}
          <span className={statusBadgeClass(deal.paymentStatus)}>
            {paymentStatusLabel(deal.paymentStatus)}
          </span>
        </p>
        <p className="muted">{recurringStatusLabel(deal)}</p>
        {deal.nextPaymentDue && deal.status === 'active' && !isReturnActPending(deal) && (
          <p className="muted">
            Следующее продление: {formatDateOnly(deal.nextPaymentDue)}
          </p>
        )}
        {isReturnActPending(deal) && (
          <p className="muted">
            Акт возврата отправлен на подписание. Аренда завершится после его
            подписания; автопродление приостановлено. Если акт не будет подписан в
            течение часа, он будет удалён и аренда продолжится.
          </p>
        )}

        {showPaymentLink ? (
          <p className="rental-payment__link">
            <a
              className="button button--ghost"
              href={deal.paymentUrl ?? undefined}
              target="_blank"
              rel="noreferrer"
            >
              Открыть ссылку на оплату
            </a>
          </p>
        ) : deal.paymentStatus === 'missing' ? (
          <p className="muted">
            Оплата будет создана автоматически после подписания необходимых
            документов.
          </p>
        ) : null}

        {canRetryPayment && (
          <div className="rental-payment__retry">
            <p className="muted">
              Оплата не прошла. Создайте новую ссылку на оплату и повторите платёж.
            </p>
            <button
              className="button"
              type="button"
              disabled={retrying}
              onClick={onRetryPayment}
            >
              {retrying ? 'Создание ссылки…' : 'Повторить оплату'}
            </button>
          </div>
        )}
      </div>

      {showPaymentLink && deal.qrCodeDataUrl && (
        <figure className="rental-payment__qr">
          <img src={deal.qrCodeDataUrl} alt="QR-код для оплаты" />
          <figcaption className="muted">Отсканируйте в приложении банка</figcaption>
        </figure>
      )}
    </div>
  )
}
