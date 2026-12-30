import { useState } from 'react'
import { formatRubles } from '../bikes/bikeDisplay'
import { useShopInfo } from '../shop/useShopInfo'
import {
  formatDateOnly,
  isReturnActPending,
  paymentMethodLabel,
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
  requireRecurringConsent?: boolean
}

function formatDaysPeriod(days: number): string {
  const mod10 = days % 10
  const mod100 = days % 100
  if (mod10 === 1 && mod100 !== 11) {
    return `${days} день`
  }
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) {
    return `${days} дня`
  }
  return `${days} суток`
}

function nextChargeDate(deal: RentalDeal): string | null {
  if (deal.nextPaymentDue) {
    return deal.nextPaymentDue
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(deal.periodEnd)
  if (!match) {
    return null
  }

  const date = new Date(
    Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]) + 1),
  )
  return date.toISOString().slice(0, 10)
}

export function RentalPaymentPanel({
  deal,
  onRetryPayment,
  retrying = false,
  requireRecurringConsent = false,
}: RentalPaymentPanelProps) {
  const [recurringConsent, setRecurringConsent] = useState(false)
  const { data: shop } = useShopInfo()
  const showPaymentLink =
    deal.paymentStatus === 'pending' && Boolean(deal.paymentUrl)
  const showRecurringConsent = requireRecurringConsent && showPaymentLink
  const paymentLinkAvailable =
    showPaymentLink && (!requireRecurringConsent || recurringConsent)
  const canRetryPayment =
    deal.paymentStatus === 'failed' &&
    deal.status === 'active' &&
    Boolean(onRetryPayment)
  const upcomingChargeDate = nextChargeDate(deal)
  const isSbp = deal.paymentMethod === 'sbp'
  const payButtonLabel = isSbp
    ? 'Оплатить через СБП'
    : 'Открыть ссылку на оплату'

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
        <p className="muted">
          Способ оплаты: {paymentMethodLabel(deal.paymentMethod)}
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

        {showRecurringConsent && (
          <div className="rental-payment__recurring">
            <p>
              <strong>Будущие списания:</strong>{' '}
              {formatRubles(deal.amountKop)} раз в {formatDaysPeriod(deal.days)} за
              продление аренды.
            </p>
            {upcomingChargeDate && (
              <p className="muted">
                Ближайшее списание: {formatDateOnly(upcomingChargeDate)}.
              </p>
            )}
            <label className="rental-payment__consent">
              <input
                type="checkbox"
                checked={recurringConsent}
                onChange={(event) => setRecurringConsent(event.target.checked)}
              />
              <span>Согласен(на) с периодическими списаниями</span>
            </label>
            {shop && (
              <p className="muted rental-payment__contacts">
                Для обращения покупателей по возврату или для отмены подписки:{' '}
                <a href={`tel:${shop.phone.replace(/[^+\d]/g, '')}`}>
                  {shop.phone}
                </a>
                {' · '}
                <a href={`mailto:${shop.email}`}>{shop.email}</a>
              </p>
            )}
          </div>
        )}

        {showPaymentLink ? (
          <p className="rental-payment__link">
            {paymentLinkAvailable ? (
              <a
                className="button button--ghost"
                href={deal.paymentUrl ?? undefined}
                target="_blank"
                rel="noreferrer"
              >
                {payButtonLabel}
              </a>
            ) : (
              <button className="button button--ghost" type="button" disabled>
                {payButtonLabel}
              </button>
            )}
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

      {showPaymentLink && paymentLinkAvailable && deal.qrCodeDataUrl && (
        <figure className="rental-payment__qr">
          <img src={deal.qrCodeDataUrl} alt="QR-код для оплаты" />
          <figcaption className="muted">
            {isSbp
              ? 'Отсканируйте QR-код в приложении банка или откройте ссылку СБП'
              : 'Отсканируйте в приложении банка'}
          </figcaption>
        </figure>
      )}
    </div>
  )
}
