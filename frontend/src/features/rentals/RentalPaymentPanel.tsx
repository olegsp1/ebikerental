import { formatRubles } from '../bikes/bikeDisplay'
import { formatDateOnly, paymentStatusLabel, statusBadgeClass } from './rentalDisplay'
import type { RentalDeal } from '../../types/rental'

interface RentalPaymentPanelProps {
  deal: RentalDeal
}

export function RentalPaymentPanel({ deal }: RentalPaymentPanelProps) {
  return (
    <div className="rental-payment">
      <div className="rental-payment__info">
        <p className="eyebrow">Оплата аренды</p>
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
          Период: {formatDateOnly(deal.periodStart)} — {formatDateOnly(deal.periodEnd)}
        </p>
        <p>
          Статус:{' '}
          <span className={statusBadgeClass(deal.paymentStatus)}>
            {paymentStatusLabel(deal.paymentStatus)}
          </span>
        </p>

        {deal.paymentUrl ? (
          <p className="rental-payment__link">
            <a
              className="button button--ghost"
              href={deal.paymentUrl}
              target="_blank"
              rel="noreferrer"
            >
              Открыть ссылку на оплату
            </a>
          </p>
        ) : (
          <p className="muted">Ссылка на оплату пока недоступна.</p>
        )}
      </div>

      {deal.qrCodeDataUrl && (
        <figure className="rental-payment__qr">
          <img src={deal.qrCodeDataUrl} alt="QR-код для оплаты" />
          <figcaption className="muted">Отсканируйте в приложении банка</figcaption>
        </figure>
      )}
    </div>
  )
}
