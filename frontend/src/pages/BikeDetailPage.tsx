import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { formatRubles, statusLabels } from '../features/bikes/bikeDisplay'
import { useBike } from '../features/bikes/useBikes'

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

  const specs: Array<[string, string]> = []
  const addSpec = (
    label: string,
    value: string | number | null | undefined,
    unit = '',
  ) => {
    if (value == null) {
      return
    }
    const text = String(value).trim()
    if (!text) {
      return
    }
    specs.push([label, `${text}${unit}`])
  }

  addSpec('Инвентарный номер', bike.inventoryNo)
  addSpec('Серийный номер', bike.serialNo)
  addSpec('Размер колёс', bike.wheelSizeIn, '"')
  addSpec('Тормоза', bike.brakes)
  addSpec('Привод', bike.drive)
  addSpec('Максимальная скорость', bike.maxSpeedKmh, ' км/ч')
  addSpec('Батарея', bike.battery)
  addSpec('Элементы батареи', bike.batteryCells)
  addSpec('Полная зарядка', bike.fullChargeHours, ' ч')
  addSpec('Пробег на 2 АКБ', bike.rangeTwoBatteriesKm, ' км')
  addSpec('Вес без батареи', bike.weightWithoutBatteryKg, ' кг')
  addSpec('Вес с батареей', bike.weightWithBatteryKg, ' кг')
  addSpec('Макс. нагрузка', bike.maxLoadKg, ' кг')
  addSpec('Защита от влаги и пыли', bike.ingressProtection)
  addSpec('Тип подножки', bike.standType)
  addSpec('Страна-производитель', bike.countryOfOrigin)
  addSpec('Гарантия', bike.warrantyInfo)
  addSpec('Срок службы', bike.serviceLife)

  const description = bike.description?.trim()
  const safetyRules = bike.safetyRules?.trim()

  return (
    <section className="bike-detail">
      <Link className="muted" to="/#catalog">
        ← Назад в каталог
      </Link>

      <div className="bike-detail__grid">
        <div className="bike-detail__main">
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

          {description && (
            <section className="panel bike-detail__section">
              <h2>Подробное описание</h2>
              <p className="bike-detail__text">{description}</p>
            </section>
          )}

          {safetyRules && (
            <section className="panel bike-detail__section">
              <h2>Правила безопасного использования</h2>
              <p className="bike-detail__text">{safetyRules}</p>
            </section>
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

          {specs.length > 0 && (
            <dl className="specs specs--detail">
              {specs.map(([label, value]) => (
                <div key={label}>
                  <dt>{label}</dt>
                  <dd>{value}</dd>
                </div>
              ))}
            </dl>
          )}
        </div>
      </div>
    </section>
  )
}
