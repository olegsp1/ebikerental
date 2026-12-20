import { useLayoutEffect } from 'react'
import type { MouseEvent } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { CatalogSection } from '../features/bikes/CatalogSection'
import { useCatalogBikes } from '../features/bikes/useBikes'

function catalogScrollTop(): number {
  const catalog = document.getElementById('catalog')
  if (!catalog) return 0

  const header = document.querySelector<HTMLElement>('.site-header')
  const headerHeight = header?.getBoundingClientRect().height ?? 0
  return catalog.getBoundingClientRect().top + window.scrollY - headerHeight
}

export function HomePage() {
  const { hash } = useLocation()
  const { isLoading } = useCatalogBikes()

  useLayoutEffect(() => {
    if (hash !== '#catalog') return

    window.scrollTo({ top: catalogScrollTop() })
  }, [hash, isLoading])

  function handleCatalogClick(event: MouseEvent<HTMLAnchorElement>) {
    event.preventDefault()
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    window.scrollTo({
      top: catalogScrollTop(),
      behavior: reduceMotion ? 'auto' : 'smooth',
    })
  }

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
            <a
              className="button button--red"
              href="#catalog"
              onClick={handleCatalogClick}
            >
              Смотреть каталог
            </a>
            <Link className="button button--ghost" to="/account">
              Личный кабинет
            </Link>
          </div>
        </div>
      </section>

      <CatalogSection />

      <section className="home-features">
        <div className="page-width">
          <div className="feature-grid">
            <article className="panel">
              <h2>Каталог</h2>
              <p>
                Только доступные модели с характеристиками, фото и ценой за
                день.
              </p>
            </article>
            <article className="panel">
              <h2>Договор онлайн</h2>
              <p>
                ПЭП через podpislon.ru: код подтверждения приходит по СМС.
              </p>
            </article>
            <article className="panel">
              <h2>Оплата по дням</h2>
              <p>
                Стоимость за сутки, история платежей, ссылка на оплату и документы
                в личном кабинете.
              </p>
            </article>
          </div>
        </div>
      </section>
    </div>
  )
}
