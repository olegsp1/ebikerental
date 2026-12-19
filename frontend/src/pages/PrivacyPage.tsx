import { Link } from 'react-router-dom'
import { SellerRequisites } from '../features/shop/SellerRequisites'
import { useShopInfo } from '../features/shop/useShopInfo'

export function PrivacyPage() {
  const { data: shop, isLoading, isError } = useShopInfo()

  return (
    <article className="legal-page">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Документы</p>
          <h1>Политика обработки персональных данных</h1>
        </div>
      </div>

      {isLoading && <p>Загрузка документов…</p>}
      {isError && (
        <p className="error">Не удалось загрузить документы. Попробуйте позже.</p>
      )}

      {shop && (
        <>
          <section className="panel legal-page__section" id="requisites">
            <h2>Реквизиты оператора</h2>
            <SellerRequisites shop={shop} />
          </section>

          <section className="panel legal-page__section" id="policy">
            <h2>Политика обработки персональных данных</h2>
            <p className="legal-page__text">{shop.privacyPolicyText}</p>
          </section>

          <p className="muted legal-page__links">
            <Link to="/offer">Условия оплаты, получения и возврата</Link>
            {' · '}
            <Link to="/#catalog">К списку велосипедов</Link>
          </p>
        </>
      )}
    </article>
  )
}
