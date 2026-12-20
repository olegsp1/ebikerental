import { Link } from 'react-router-dom'
import type { Bike } from '../../types/bike'
import { formatRubles } from './bikeDisplay'

export interface BikeModelGroup {
  key: string
  name: string
  bikes: Bike[]
}

export function BikeModelCard({ model }: { model: BikeModelGroup }) {
  const available = model.bikes.filter((bike) => bike.status === 'available')
  const coverBike =
    available.find((bike) => bike.photos.length > 0) ??
    model.bikes.find((bike) => bike.photos.length > 0)
  const cover = coverBike?.photos[0]
  const priced = available.length > 0 ? available : model.bikes
  const minPrice = Math.min(...priced.map((bike) => bike.dailyPriceKop))
  const hasPriceRange = priced.some((bike) => bike.dailyPriceKop !== minPrice)
  const oldPrices = priced.map((bike) => bike.dailyPriceWithoutDiscountKop)
  const commonOldPrice =
    oldPrices.length > 0 &&
    oldPrices[0] != null &&
    oldPrices.every((price) => price === oldPrices[0])
      ? oldPrices[0]
      : null

  return (
    <Link
      className="bike-card bike-card--link"
      to={`/?model=${encodeURIComponent(model.key)}`}
    >
      <div className="bike-card__header">
        <div>
          <p className="bike-card__category">Модель</p>
          <p className="bike-card__meta">
            Доступно: {available.length} · Всего: {model.bikes.length}
          </p>
        </div>
        {available.length > 0 ? (
          <span className="badge badge--available">В наличии</span>
        ) : (
          <span className="badge badge--service">Нет в наличии</span>
        )}
      </div>

      <div className="bike-card__media">
        {cover ? (
          <img src={cover.url} alt={model.name} loading="lazy" />
        ) : (
          <div className="bike-card__placeholder">Нет фото</div>
        )}
      </div>

      <div className="bike-card__footer">
        <h3 className="bike-card__name">{model.name}</h3>
        <div className="bike-card__price">
          {commonOldPrice != null && (
            <s className="price-old">{formatRubles(commonOldPrice)}</s>
          )}
          <span className="price-badge">
            {hasPriceRange ? 'от ' : ''}
            {formatRubles(minPrice)}
            <small>/ день</small>
          </span>
        </div>
      </div>
    </Link>
  )
}
