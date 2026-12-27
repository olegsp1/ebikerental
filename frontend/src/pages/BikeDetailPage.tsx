import { useEffect, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { bikeRequestsApi } from '../api/bikeRequests'
import { useAuth } from '../features/auth/authContext'
import { formatRubles, statusLabels } from '../features/bikes/bikeDisplay'
import { useBike } from '../features/bikes/useBikes'

export function BikeDetailPage() {
  const { id } = useParams<{ id: string }>()
  const { data: bike, isLoading, isError, error } = useBike(id)
  const { session } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [activePhotoId, setActivePhotoId] = useState<string | null>(null)
  const [lightboxPhotoId, setLightboxPhotoId] = useState<string | null>(null)
  const [requestDays, setRequestDays] = useState('1')
  const [requestState, setRequestState] = useState<{
    bikeId: string
    tone: 'success' | 'error'
    text: string
  } | null>(null)

  useEffect(() => {
    if (!lightboxPhotoId) {
      return
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setLightboxPhotoId(null)
      }
    }

    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    window.addEventListener('keydown', handleKeyDown)

    return () => {
      document.body.style.overflow = previousOverflow
      window.removeEventListener('keydown', handleKeyDown)
    }
  }, [lightboxPhotoId])

  const requestMutation = useMutation({
    mutationFn: ({ bikeId, days }: { bikeId: string; days: number }) =>
      bikeRequestsApi.create(bikeId, days),
    onSuccess: (_request, variables) => {
      setRequestState({
        bikeId: variables.bikeId,
        tone: 'success',
        text: `Заявка на ${variables.days} сут. подана. Администратор свяжется с вами.`,
      })
    },
    onError: (requestError, variables) => {
      setRequestState({
        bikeId: variables.bikeId,
        tone: 'error',
        text:
          requestError instanceof Error
            ? requestError.message
            : 'Не удалось подать заявку.',
      })
    },
  })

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
  const lightboxPhoto = lightboxPhotoId
    ? (bike.photos.find((photo) => photo.id === lightboxPhotoId) ?? null)
    : null
  const otherPhotos = bike.photos.filter(
    (photo) => photo.id !== activePhoto?.id,
  )
  const sidePhotos = otherPhotos.slice(0, 2)
  const extraPhotos = otherPhotos.slice(2)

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
  addSpec('Зарядное устройство', bike.charger)
  addSpec('Страна-производитель', bike.countryOfOrigin)
  addSpec('Гарантия', bike.warrantyInfo)
  addSpec('Срок службы', bike.serviceLife)

  const description = bike.description?.trim()
  const safetyRules = bike.safetyRules?.trim()
  const oldPriceKop = bike.dailyPriceWithoutDiscountKop
  const currentRequestState =
    requestState?.bikeId === bike.id ? requestState : null
  const requestSubmitted = currentRequestState?.tone === 'success'
  const parsedRequestDays = Number.parseInt(requestDays, 10)
  const requestDaysCount =
    Number.isFinite(parsedRequestDays) &&
    parsedRequestDays >= 1 &&
    parsedRequestDays <= 365
      ? parsedRequestDays
      : 0

  function handleBikeRequest() {
    if (!bike) {
      return
    }

    if (session?.role !== 'customer') {
      const returnTo = `${location.pathname}${location.search}`
      navigate(`/login?returnTo=${encodeURIComponent(returnTo)}`)
      return
    }

    if (requestDaysCount === 0) {
      setRequestState({
        bikeId: bike.id,
        tone: 'error',
        text: 'Укажите количество дней аренды от 1 до 365.',
      })
      return
    }

    requestMutation.mutate({ bikeId: bike.id, days: requestDaysCount })
  }

  function openLightbox(photoId: string) {
    setActivePhotoId(photoId)
    setLightboxPhotoId(photoId)
  }

  function stepLightbox(offset: number) {
    if (!bike || !lightboxPhotoId || bike.photos.length === 0) {
      return
    }

    const currentIndex = bike.photos.findIndex(
      (photo) => photo.id === lightboxPhotoId,
    )
    if (currentIndex === -1) {
      return
    }

    const nextIndex =
      (currentIndex + offset + bike.photos.length) % bike.photos.length
    openLightbox(bike.photos[nextIndex].id)
  }

  return (
    <section className="bike-detail">
      <Link className="bike-detail__back" to="/#catalog">
        ← Назад в каталог
      </Link>

      <article className="bike-product">
        <header className="bike-product__header">
          <div className="bike-product__title">
            <p className="eyebrow">Электровелосипед</p>
            <div className="bike-product__name-row">
              <h1>{bike.name}</h1>
              <span className={`badge badge--${bike.status}`}>
                {statusLabels[bike.status]}
              </span>
            </div>
            <p className="bike-product__meta">
              Инв. № {bike.inventoryNo}
              {bike.serialNo ? ` · Серийный № ${bike.serialNo}` : ''}
            </p>
          </div>

          <div className="bike-product__price">
            <p className="bike-product__price-value">
              {oldPriceKop != null && (
                <s className="price-old">{formatRubles(oldPriceKop)}</s>
              )}
              <strong>{formatRubles(bike.dailyPriceKop)}</strong>
              <span>/ день</span>
            </p>
            <p className="bike-product__deposit">
              Залог: {formatRubles(bike.depositKop)}
            </p>
          </div>
        </header>

        <div className="bike-product__body">
          <div className="bike-product__info">
            {(description || specs.length > 0 || safetyRules) && (
              <div className="bike-product__details-list">
                {description && (
                  <section className="bike-product__section">
                    <p className="bike-product__text">{description}</p>
                  </section>
                )}

                {specs.length > 0 && (
                  <section className="bike-product__section">
                    <h2>Характеристики</h2>
                    <dl className="bike-product__specs">
                      {specs.map(([label, value]) => (
                        <div key={label}>
                          <dt>{label}</dt>
                          <dd>{value}</dd>
                        </div>
                      ))}
                    </dl>
                  </section>
                )}

                {safetyRules && (
                  <section className="bike-product__section">
                    <h2>Правила безопасного пользования</h2>
                    <p className="bike-product__text">{safetyRules}</p>
                  </section>
                )}
              </div>
            )}

            {session?.role !== 'admin' && (
              <div className="bike-product__request">
                <label className="bike-product__request-days">
                  Количество дней аренды
                  <input
                    type="number"
                    min="1"
                    max="365"
                    value={requestDays}
                    disabled={requestMutation.isPending || requestSubmitted}
                    onChange={(event) => setRequestDays(event.target.value)}
                  />
                </label>
                {requestDaysCount > 0 && (
                  <p className="muted">
                    Стоимость аренды: {formatRubles(bike.dailyPriceKop * requestDaysCount)}{' '}
                    за {requestDaysCount} сут.
                  </p>
                )}
                <button
                  className="button"
                  type="button"
                  disabled={requestMutation.isPending || requestSubmitted}
                  onClick={handleBikeRequest}
                >
                  {requestMutation.isPending
                    ? 'Отправка…'
                    : requestSubmitted
                      ? 'Заявка подана'
                      : 'Подать заявку'}
                </button>
                {!session && (
                  <p className="muted">
                    Войдите или зарегистрируйтесь, чтобы подать заявку.
                  </p>
                )}
                {currentRequestState && (
                  <p
                    className={
                      currentRequestState.tone === 'success'
                        ? 'success'
                        : 'error'
                    }
                  >
                    {currentRequestState.text}
                  </p>
                )}
              </div>
            )}
          </div>

          <div className="bike-product__gallery">
            <button
              type="button"
              className="bike-product__main-photo"
              disabled={!activePhoto}
              onClick={() => activePhoto && openLightbox(activePhoto.id)}
              aria-label="Открыть фото на весь экран"
            >
              {activePhoto ? (
                <img src={activePhoto.url} alt={bike.name} />
              ) : (
                <span className="bike-product__placeholder">Нет фото</span>
              )}
            </button>

            {sidePhotos.length > 0 && (
              <div className="bike-product__side-photos">
                {sidePhotos.map((photo) => (
                  <button
                    key={photo.id}
                    type="button"
                    className="bike-product__side-photo"
                    onClick={() => openLightbox(photo.id)}
                    aria-label="Открыть фото на весь экран"
                  >
                    <img src={photo.url} alt="" />
                  </button>
                ))}
              </div>
            )}

            {extraPhotos.length > 0 && (
              <div className="bike-product__thumbs" aria-label="Другие фото">
                {extraPhotos.map((photo) => (
                  <button
                    key={photo.id}
                    type="button"
                    className="bike-product__thumb"
                    onClick={() => openLightbox(photo.id)}
                    aria-label="Открыть фото на весь экран"
                  >
                    <img src={photo.url} alt="" />
                  </button>
                ))}
              </div>
            )}
          </div>
        </div>
      </article>

      {lightboxPhoto && (
        <div
          className="photo-lightbox"
          role="dialog"
          aria-modal="true"
          aria-label="Фото велосипеда"
          onClick={() => setLightboxPhotoId(null)}
        >
          <button
            type="button"
            className="photo-lightbox__close"
            onClick={() => setLightboxPhotoId(null)}
            aria-label="Закрыть"
          >
            ×
          </button>

          {bike.photos.length > 1 && (
            <>
              <button
                type="button"
                className="photo-lightbox__nav photo-lightbox__nav--prev"
                onClick={(event) => {
                  event.stopPropagation()
                  stepLightbox(-1)
                }}
                aria-label="Предыдущее фото"
              >
                ‹
              </button>
              <button
                type="button"
                className="photo-lightbox__nav photo-lightbox__nav--next"
                onClick={(event) => {
                  event.stopPropagation()
                  stepLightbox(1)
                }}
                aria-label="Следующее фото"
              >
                ›
              </button>
            </>
          )}

          <img
            className="photo-lightbox__image"
            src={lightboxPhoto.url}
            alt={bike.name}
            onClick={(event) => event.stopPropagation()}
          />
        </div>
      )}
    </section>
  )
}
