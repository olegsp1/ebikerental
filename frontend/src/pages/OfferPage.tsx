import { useEffect } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { SellerRequisites } from '../features/shop/SellerRequisites'
import { useShopInfo } from '../features/shop/useShopInfo'

export function OfferPage() {
  const { data: shop, isLoading, isError } = useShopInfo()
  const location = useLocation()

  useEffect(() => {
    if (!location.hash || !shop) {
      return
    }
    const target = document.getElementById(location.hash.slice(1))
    target?.scrollIntoView({ block: 'start' })
  }, [location.hash, shop])

  return (
    <article className="legal-page">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Документы</p>
          <h1>Публичная оферта и правила аренды</h1>
        </div>
      </div>

      {isLoading && <p>Загрузка документов…</p>}
      {isError && (
        <p className="error">Не удалось загрузить документы. Попробуйте позже.</p>
      )}

      {shop && (
        <>
          <section className="panel legal-page__section" id="requisites">
            <h2>Реквизиты продавца</h2>
            <SellerRequisites shop={shop} />
          </section>

          <section className="panel legal-page__section" id="offer">
            <h2>Публичная оферта</h2>
            <p className="legal-page__text">{shop.offerText}</p>
          </section>

          <section className="panel legal-page__section">
            <h2>Условия оплаты, получения и возврата</h2>
            <div className="legal-page__terms">
              <div>
                <h3>Оплата</h3>
                <p>{shop.paymentTerms}</p>
              </div>
              <div>
                <h3>Получение и доставка</h3>
                <p>{shop.deliveryTerms}</p>
              </div>
              <div>
                <h3>Возврат</h3>
                <p>{shop.returnTerms}</p>
              </div>
            </div>
          </section>

          <section className="panel legal-page__section" id="rental-rules">
            <h2>Правила аренды</h2>
            <p className="legal-page__text">{shop.rentalRules}</p>
          </section>

          <p className="muted legal-page__links">
            <Link to="/privacy">Политика обработки персональных данных</Link>
            {' · '}
            <Link to="/bikes">К списку велосипедов</Link>
          </p>
        </>
      )}
    </article>
  )
}
