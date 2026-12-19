import { Link } from 'react-router-dom'
import { SellerRequisites } from '../features/shop/SellerRequisites'
import { useShopInfo } from '../features/shop/useShopInfo'

export function OfferPage() {
  const { data: shop, isLoading, isError } = useShopInfo()

  return (
    <article className="legal-page">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Документы</p>
          <h1>Условия оплаты, получения и возврата</h1>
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

          <p className="muted legal-page__links">
            <Link to="/privacy">Политика обработки персональных данных</Link>
            {' · '}
            <Link to="/#catalog">К списку велосипедов</Link>
          </p>
        </>
      )}
    </article>
  )
}
