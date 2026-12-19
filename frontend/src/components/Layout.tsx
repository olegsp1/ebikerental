import { NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'
import { ShopFooter } from '../features/shop/ShopFooter'
import { BrandMark } from './BrandMark'

const baseNavItems: Array<{ to: string; label: string; end?: boolean }> = [
  { to: '/', label: 'Главная', end: true },
  { to: '/bikes', label: 'Электровелосипеды' },
]

export function Layout() {
  const { session, isAdmin, signOut } = useAuth()
  const { pathname } = useLocation()

  const navItems = [
    ...baseNavItems,
    ...(session?.role === 'customer'
      ? [{ to: '/account', label: 'Личный кабинет' }]
      : []),
    ...(isAdmin ? [{ to: '/admin', label: 'Админка' }] : []),
  ]

  const isWidePage = pathname === '/' || pathname === '/bikes'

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
