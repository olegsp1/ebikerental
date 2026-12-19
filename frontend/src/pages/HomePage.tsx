import { Link } from 'react-router-dom'
import { BrandMark } from '../components/BrandMark'
import { BikeCard } from '../features/bikes/BikeCard'
import { HeroBikeArt } from '../features/bikes/HeroBikeArt'
import { useAvailableBikes } from '../features/bikes/useBikes'

export function HomePage() {
  const { data: bikes, isLoading, isError } = useAvailableBikes()

  return (
    <div className="home-page">
      <section className="hero">
        <div className="page-width hero__inner">
          <div className="hero__content">
            <BrandMark className="brand-mark--hero" />
            <p className="hero__tagline">
              <span className="hero__tagline-mark">
                Аренда электровелосипедов топ-класса
              </span>
              <span>по отличным ценам</span>
            </p>
            <p className="hero__lead">
              Выберите доступный велосипед, оформите договор онлайн и оплачивайте
              аренду раз в неделю — без лишних хлопот.
            </p>
            <div className="actions hero__actions">
              <Link className="button" to="/bikes">
                Смотреть каталог
              </Link>
              <Link className="button button--ghost" to="/account">
                Личный кабинет
              </Link>
            </div>
          </div>

          <div className="hero__art">
            <HeroBikeArt />
          </div>
        </div>
      </section>

      <section className="catalog-band">
        <div className="page-width">
          <div className="catalog-panel">
            <div className="catalog-panel__header">
              <h2 className="catalog-panel__title">Новинки</h2>
              <Link className="button button--red" to="/bikes">
                Весь каталог
              </Link>
            </div>

            {isLoading && (
              <p className="catalog-state">Загрузка каталога…</p>
            )}
            {isError && (
              <p className="catalog-state catalog-state--error">
                Не удалось загрузить каталог. Попробуйте позже.
              </p>
            )}
            {!isLoading && !isError && bikes && bikes.length === 0 && (
              <p className="catalog-state">Сейчас нет доступных велосипедов.</p>
            )}
            {bikes && bikes.length > 0 && (
              <div className="bike-grid">
                {bikes.slice(0, 3).map((bike) => (
                  <BikeCard key={bike.id} bike={bike} />
                ))}
              </div>
            )}
          </div>
        </div>
      </section>

      <section className="home-features">
        <div className="page-width">
          <div className="feature-grid">
            <article className="panel">
              <h2>Каталог</h2>
              <p>
                Только доступные модели с характеристиками, фото и ценой за
                неделю.
              </p>
            </article>
            <article className="panel">
              <h2>Договор онлайн</h2>
              <p>
                ПЭП через podpislon.ru: код подтверждения приходит по СМС.
              </p>
            </article>
            <article className="panel">
              <h2>Оплата раз в неделю</h2>
              <p>
                История платежей, ссылка на оплату и документы в личном
                кабинете.
              </p>
            </article>
          </div>
        </div>
      </section>
    </div>
  )
}
