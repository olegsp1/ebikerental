import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { formatRubles, statusLabels } from '../features/bikes/bikeDisplay'
import { useBike } from '../features/bikes/useBikes'
import { ShopInfoPanel } from '../features/shop/ShopInfoPanel'

export function BikeDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { data: bike, isLoading, isError, error } = useBike(id)
  const [activePhotoId, setActivePhotoId] = useState<string | null>(null)

  if (isLoading) {
    return <p>Загрузка велосипеда…</p>
  }

  if (isError) {
    return (
      <p className="error">
        Не удалось загрузить велосипед:{' '}
        {error instanceof Error ? error.message : 'неизвестная ошибка'}
      </p>
    )
  }

  if (!bike) {
    return <p className="muted">Велосипед не найден.</p>
  }

  const activePhoto =
    bike.photos.find((photo) => photo.id === activePhotoId) ?? bike.photos[0]

  const specs: Array<[string, string]> = [
    ['Инвентарный номер', bike.inventoryNo],
    ['Серийный номер', bike.serialNo ?? '—'],
    ['Размер колёс', bike.wheelSizeIn != null ? `${bike.wheelSizeIn}"` : '—'],
    ['Тормоза', bike.brakes ?? '—'],
    ['Привод', bike.drive ?? '—'],
    ['Максимальная скорость', bike.maxSpeedKmh != null ? `${bike.maxSpeedKmh} км/ч` : '—'],
    ['Батарея', bike.battery ?? '—'],
    ['Элементы батареи', bike.batteryCells ?? '—'],
    ['Полная зарядка', bike.fullChargeHours != null ? `${bike.fullChargeHours} ч` : '—'],
    ['Пробег на 2 АКБ', bike.rangeTwoBatteriesKm != null ? `${bike.rangeTwoBatteriesKm} км` : '—'],
    ['Вес без батареи', bike.weightWithoutBatteryKg != null ? `${bike.weightWithoutBatteryKg} кг` : '—'],
    ['Вес с батареей', bike.weightWithBatteryKg != null ? `${bike.weightWithBatteryKg} кг` : '—'],
    ['Макс. нагрузка', bike.maxLoadKg != null ? `${bike.maxLoadKg} кг` : '—'],
    ['Защита от влаги и пыли', bike.ingressProtection ?? '—'],
    ['Тип подножки', bike.standType ?? '—'],
    ['Страна-производитель', bike.countryOfOrigin ?? '—'],
    ['Гарантия', bike.warrantyInfo ?? '—'],
    ['Срок службы', bike.serviceLife ?? '—'],
  ]

  return (
    <section className="bike-detail">
      <Link className="muted" to="/bikes">
        ← Назад в каталог
      </Link>

      <div className="bike-detail__grid">
        <div className="gallery">
          <div className="gallery__main">
            {activePhoto ? (
              <img src={activePhoto.url} alt={bike.name} />
            ) : (
              <div className="bike-card__placeholder">Нет фото</div>
            )}
          </div>

          {bike.photos.length > 1 && (
            <div className="gallery__thumbs">
              {bike.photos.map((photo) => (
                <button
                  key={photo.id}
                  type="button"
                  className={
                    photo.id === activePhoto?.id
                      ? 'gallery__thumb gallery__thumb--active'
                      : 'gallery__thumb'
                  }
                  onClick={() => setActivePhotoId(photo.id)}
                  aria-label="Показать фото"
                >
                  <img src={photo.url} alt="" />
                </button>
              ))}
            </div>
          )}
        </div>

        <div className="panel bike-detail__info">
          <div className="bike-card__header">
            <div>
              <p className="eyebrow">Электровелосипед</p>
              <h1>{bike.name}</h1>
            </div>
            <span className={`badge badge--${bike.status}`}>{statusLabels[bike.status]}</span>
          </div>

          <div className="bike-card__footer">
            <strong>{formatRubles(bike.weeklyPriceKop)}</strong>
            <span className="muted">/ неделя</span>
          </div>

          <p className="muted">Залог: {formatRubles(bike.depositKop)}</p>

          {bike.description && (
            <p className="bike-detail__description">{bike.description}</p>
          )}

          <dl className="specs specs--detail">
            {specs.map(([label, value]) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>

          {bike.safetyRules && (
            <div className="bike-detail__rules">
              <h2>Правила безопасного использования</h2>
              <p>{bike.safetyRules}</p>
            </div>
          )}
        </div>
      </div>

      <ShopInfoPanel />
    </section>
  )
}
