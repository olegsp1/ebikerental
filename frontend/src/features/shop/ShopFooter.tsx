import { Link } from 'react-router-dom'
import { toHref } from './shopLinks'
import { useShopInfo } from './useShopInfo'

/**
 * Site footer with the seller requisites required for card payments and links to the
 * offer/rental rules page. The data comes from `GET /api/shop` (`Shop:*` configuration),
 * so real seller details are never hardcoded in the UI.
 */
export function ShopFooter() {
  const { data: shop } = useShopInfo()

  return (
    <footer className="footer">
      <div className="footer__inner">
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
              {' · '}
              {shop.workingHours}
            </p>
            <p>
              <a href={toHref(shop.site)} target="_blank" rel="noreferrer">
                {shop.site}
              </a>
            </p>
          </address>
        )}

        <p className="footer__links">
          <Link to="/offer">Публичная оферта</Link>
          {' · '}
          <Link to="/offer#rental-rules">Правила аренды</Link>
          {' · '}
          <Link to="/privacy">Политика обработки персональных данных</Link>
        </p>

        <p className="footer__copy muted">eBikeRental · аренда электровелосипедов</p>
      </div>
    </footer>
  )
}
