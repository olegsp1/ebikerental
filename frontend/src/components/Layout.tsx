import type { MouseEvent } from 'react'
import { NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'
import { ShopFooter } from '../features/shop/ShopFooter'
import { BrandMark } from './BrandMark'

const baseNavItems: Array<{ to: string; label: string; end?: boolean }> = [
  { to: '/', label: 'Главная', end: true },
]

const adminNavItems: Array<{
  to: string
  label: string
  end?: boolean
  superAdminOnly?: boolean
}> = [
  { to: '/admin', label: 'Обзор', end: true },
  { to: '/admin/payments', label: 'Оплаты и чеки' },
  { to: '/admin/bikes', label: 'Велосипеды в системе' },
  { to: '/admin/bike-requests', label: 'Заявки на велосипеды' },
  { to: '/admin/rentals', label: 'Сделки аренды' },
  { to: '/admin/passport', label: 'Персональные данные' },
  { to: '/admin/documents', label: 'Электронные документы' },
  { to: '/admin/admins', label: 'Администраторы', superAdminOnly: true },
]

function blurAfterPointerClick(event: MouseEvent<HTMLAnchorElement>) {
  if (event.detail > 0) {
    event.currentTarget.blur()
  }
}

export function Layout() {
  const { session, isAdmin, isSuperAdmin, signOut } = useAuth()
  const { pathname } = useLocation()

  const navItems = [
    ...baseNavItems,
    ...(session?.role === 'customer'
      ? [{ to: '/account', label: 'Личный кабинет' }]
      : []),
  ]
  const visibleAdminNavItems = adminNavItems.filter(
    (item) => !item.superAdminOnly || isSuperAdmin,
  )

  const isWidePage = pathname === '/'

  return (
    <div className="app-shell">
      <header className="site-header">
        <div className="announcement-bar">
          --- Аренда наших{' '}
          <strong>электровелосипедов топ-класса</strong> по отличным ценам ---
        </div>
        <div className="topbar">
          <NavLink
            to="/"
            className="brand"
            aria-label="Legendary Electrosport — на главную"
          >
            <BrandMark />
          </NavLink>
          <nav className="nav" aria-label="Основная навигация">
            {navItems.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  isActive ? 'nav__link nav__link--active' : 'nav__link'
                }
              >
                {item.label}
              </NavLink>
            ))}
            {isAdmin && (
              <div className="nav__dropdown-wrap">
                <NavLink
                  to="/admin"
                  onClick={blurAfterPointerClick}
                  className={({ isActive }) =>
                    isActive ? 'nav__link nav__link--active' : 'nav__link'
                  }
                >
                  Админка
                </NavLink>
                <div className="nav__dropdown" aria-label="Разделы админки">
                  {visibleAdminNavItems.map((item) => (
                    <NavLink
                      key={item.to}
                      to={item.to}
                      end={item.end}
                      onClick={blurAfterPointerClick}
                      className={({ isActive }) =>
                        isActive
                          ? 'nav__dropdown-link nav__dropdown-link--active'
                          : 'nav__dropdown-link'
                      }
                    >
                      {item.label}
                    </NavLink>
                  ))}
                </div>
              </div>
            )}
          </nav>
          {session ? (
            <div className="user-menu">
              <span className="muted">{session.displayName}</span>
              <button
                className="button button--ghost"
                type="button"
                onClick={signOut}
              >
                Выйти
              </button>
            </div>
          ) : (
            <NavLink to="/login" className="button button--ghost">
              Войти
            </NavLink>
          )}
        </div>
      </header>
      <main className={isWidePage ? 'main main--wide' : 'main'}>
        <Outlet />
      </main>
      <ShopFooter />
    </div>
  )
}
