import { Link } from 'react-router-dom'
import { BikeCard } from '../features/bikes/BikeCard'
import { useAvailableBikes } from '../features/bikes/useBikes'

export function HomePage() {
  const { data: bikes } = useAvailableBikes()

  return (
    <>
      <section className="hero">
        <p className="eyebrow">Сервис аренды</p>
        <h1>Электровелосипед на неделю — без лишних хлопот</h1>
        <p className="lead">
          Выберите доступный велосипед, заключите договор через СМС-подпись и оплачивайте
          аренду раз в неделю.
        </p>
        <div className="actions">
          <Link className="button" to="/bikes">
            Смотреть велосипеды
          </Link>
          <Link className="button button--ghost" to="/account">
            Личный кабинет
          </Link>
        </div>
        <div className="feature-grid">
          <article className="panel">
            <h2>Каталог</h2>
            <p>Только доступные модели с характеристиками и ценой.</p>
          </article>
          <article className="panel">
            <h2>Договор онлайн</h2>
            <p>ПЭП через podpislon.ru: код подтверждения приходит по СМС.</p>
          </article>
          <article className="panel">
            <h2>Оплата раз в неделю</h2>
            <p>История платежей и документы в личном кабинете.</p>
          </article>
        </div>
      </section>

      {bikes && bikes.length > 0 && (
        <section className="home-bikes">
          <div className="page-heading">
            <div>
              <p className="eyebrow">Каталог</p>
              <h2>Доступные велосипеды</h2>
            </div>
            <Link className="button button--ghost" to="/bikes">
              Все велосипеды
            </Link>
          </div>
          <div className="bike-grid">
            {bikes.slice(0, 3).map((bike) => (
              <BikeCard key={bike.id} bike={bike} />
            ))}
          </div>
        </section>
      )}
    </>
  )
}
