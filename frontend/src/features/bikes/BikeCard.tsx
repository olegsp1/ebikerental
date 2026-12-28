import { Link } from 'react-router-dom'
import type { Bike } from '../../types/bike'
import { formatRubles, statusLabels } from './bikeDisplay'

export function BikeListRow({ bike }: { bike: Bike }) {
  const oldPriceKop = bike.dailyPriceWithoutDiscountKop

  return (
    <Link className="bike-list-row" to={`/bikes/${bike.id}`}>
      <div className="bike-list-row__info">
        <strong className="bike-list-row__name">{bike.name}</strong>
        <span className="muted">Инв. № {bike.inventoryNo}</span>
      </div>
      <span className={`badge badge--${bike.status}`}>
        {statusLabels[bike.status]}
      </span>
      <div className="bike-list-row__price">
        {oldPriceKop != null && (
          <s className="price-old">{formatRubles(oldPriceKop)}</s>
        )}
        <span className="price-badge">
          {formatRubles(bike.dailyPriceKop)}
          <small>/ день</small>
        </span>
      </div>
    </Link>
  )
}

export function BikeCard({ bike }: { bike: Bike }) {
  const cover = bike.photos[0]
  const oldPriceKop = bike.dailyPriceWithoutDiscountKop

  return (
    <Link className="bike-card bike-card--link" to={`/bikes/${bike.id}`}>
      <div className="bike-card__header">
        <div>
          <p className="bike-card__category">Электровелосипед</p>
          <p className="bike-card__meta">Инв. № {bike.inventoryNo}</p>
        </div>
        <span className={`badge badge--${bike.status}`}>
          {statusLabels[bike.status]}
        </span>
      </div>

      <div className="bike-card__media">
        {cover ? (
          <img src={cover.url} alt={bike.name} loading="lazy" />
        ) : (
          <div className="bike-card__placeholder">Нет фото</div>
        )}
      </div>

      <div className="bike-card__footer">
        <h3 className="bike-card__name">{bike.name}</h3>
        <div className="bike-card__price">
          {oldPriceKop != null && (
            <s className="price-old">{formatRubles(oldPriceKop)}</s>
          )}
          <span className="price-badge">
            {formatRubles(bike.dailyPriceKop)}
            <small>/ день</small>
          </span>
        </div>
      </div>
    </Link>
  )
}
