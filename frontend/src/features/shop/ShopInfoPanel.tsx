import { useShopInfo } from './useShopInfo'

function toHref(value: string) {
  return /^https?:\/\//i.test(value) ? value : `https://${value}`
}

export function ShopInfoPanel() {
  const { data: shop } = useShopInfo()

  if (!shop) {
    return null
  }

  return (
    <section className="panel shop-info" aria-labelledby="shop-info-title">
      <h2 id="shop-info-title">Продавец и условия аренды</h2>
      <p className="muted">
        Сведения размещены для оплаты банковской картой: реквизиты продавца, контакты и
        правила аренды.
      </p>

      <dl className="shop-info__grid">
        <div>
          <dt>Продавец</dt>
          <dd>{shop.sellerFullName || shop.sellerName}</dd>
        </div>
        <div>
          <dt>ИНН</dt>
          <dd>{shop.inn}</dd>
        </div>
        {shop.ogrn && (
          <div>
            <dt>ОГРН / ОГРНИП</dt>
            <dd>{shop.ogrn}</dd>
          </div>
        )}
        <div>
          <dt>Адрес</dt>
          <dd>{shop.address}</dd>
        </div>
        {shop.returnAddress !== shop.address && (
          <div>
            <dt>Адрес для возврата</dt>
            <dd>{shop.returnAddress}</dd>
          </div>
        )}
        <div>
          <dt>Режим работы</dt>
          <dd>{shop.workingHours}</dd>
        </div>
        <div>
          <dt>Телефон</dt>
          <dd>
            <a href={`tel:${shop.phone.replace(/[^+\d]/g, '')}`}>{shop.phone}</a>
          </dd>
        </div>
        <div>
          <dt>Электронная почта</dt>
          <dd>
            <a href={`mailto:${shop.email}`}>{shop.email}</a>
          </dd>
        </div>
        <div>
          <dt>Сайт</dt>
          <dd>
            <a href={toHref(shop.site)} target="_blank" rel="noreferrer">
              {shop.site}
            </a>
          </dd>
        </div>
      </dl>

      <div className="shop-info__terms">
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

      <p className="muted shop-info__links">
        <a href={toHref(shop.offerUrl)} target="_blank" rel="noreferrer">
          Публичная оферта и правила аренды
        </a>
        {' · '}
        <a href={toHref(shop.privacyPolicyUrl)} target="_blank" rel="noreferrer">
          Политика обработки персональных данных
        </a>
      </p>
    </section>
  )
}
