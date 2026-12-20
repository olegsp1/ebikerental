import { BrandMark } from '../../components/BrandMark'
import { toHref } from './shopLinks'
import { useShopInfo } from './useShopInfo'

/**
 * Site footer with the seller requisites required for card payments. The data comes
 * from `GET /api/shop` (`Shop:*` configuration), so real seller details are never
 * hardcoded in the UI.
 */
export function ShopFooter() {
  const { data: shop } = useShopInfo()

  return (
    <footer className="footer">
      <div className="footer__inner">
        <div className="footer__brand">
          <BrandMark />
        </div>

        {shop && (
          <address className="footer__seller">
            <p>
              <strong>{shop.sellerFullName || shop.sellerName}</strong>
            </p>
            <p>
              ИНН {shop.inn}
              {shop.ogrn && <> · ОГРНИП {shop.ogrn}</>}
            </p>
            <p>{shop.address}</p>
            <p>
              <a href={`tel:${shop.phone.replace(/[^+\d]/g, '')}`}>{shop.phone}</a>
              {' · '}
              <a href={`mailto:${shop.email}`}>{shop.email}</a>
            </p>
            <p>
              <a href={toHref(shop.site)} target="_blank" rel="noreferrer">
                {shop.site}
              </a>
            </p>
          </address>
        )}

        <p className="footer__links">
          <a href="/docs/privacy_policy_final.pdf" target="_blank" rel="noreferrer">
            Политика обработки персональных данных
          </a>
        </p>

        <p className="footer__copy muted">
          Legendary Electrosport · аренда электровелосипедов
        </p>
      </div>
    </footer>
  )
}
