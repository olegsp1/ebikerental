import { Link } from 'react-router-dom'
import { BikeCard } from '../features/bikes/BikeCard'
import { useAvailableBikes } from '../features/bikes/useBikes'

export function HomePage() {
  const { data: bikes, isLoading, isError } = useAvailableBikes()

  return (
    <div className="home-page">
      <section className="hero hero--banner">
        <h1 className="sr-only">
          Legendary Electrosport — аренда электровелосипедов
        </h1>
        <img
          className="hero__banner"
          src="/images/legendary-electrosport-hero.jpg"
          alt="Legendary Electrosport — аренда электровелосипедов высокой производительности по доступным ценам"
          width={1672}
          height={941}
        />
        <div className="hero__overlay">
          <div className="actions hero__actions">
            <Link className="button button--red" to="/bikes">
              Смотреть каталог
            </Link>
            <Link className="button button--ghost" to="/account">
              Личный кабинет
            </Link>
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
