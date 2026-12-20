import { Link } from 'react-router-dom'
import type { Bike } from '../../types/bike'
import { formatRubles, statusLabels } from './bikeDisplay'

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
