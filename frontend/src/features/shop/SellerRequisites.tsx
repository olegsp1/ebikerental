import type { ShopInfo } from '../../types/shop'
import { toHref } from './shopLinks'

/**
 * Seller requisites block shared by the legal pages (`/offer`, `/privacy`).
 */
export function SellerRequisites({ shop }: { shop: ShopInfo }) {
  return (
    <dl className="legal-page__requisites">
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
          <dt>ОГРНИП</dt>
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
  )
}
