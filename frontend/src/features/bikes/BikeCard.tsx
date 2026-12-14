import { Link } from 'react-router-dom'
import type { Bike } from '../../types/bike'
import { formatRubles, statusLabels } from './bikeDisplay'

export function BikeCard({ bike }: { bike: Bike }) {
  const cover = bike.photos[0]

  return (
    <Link className="bike-card bike-card--link" to={`/bikes/${bike.id}`}>
      <div className="bike-card__media">
        {cover ? (
          <img src={cover.url} alt={bike.name} loading="lazy" />
        ) : (
          <div className="bike-card__placeholder">Нет фото</div>
        )}
      </div>

      <div className="bike-card__header">
        <div>
          <h3>{bike.name}</h3>
          <p className="muted">Инв. № {bike.inventoryNo}</p>
        </div>
        <span className={`badge badge--${bike.status}`}>{statusLabels[bike.status]}</span>
      </div>

      <div className="bike-card__footer">
        <strong>{formatRubles(bike.weeklyPriceKop)}</strong>
        <span className="muted">/ неделя</span>
      </div>
    </Link>
  )
}
