import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'

const baseNavItems: Array<{ to: string; label: string; end?: boolean }> = [
  { to: '/', label: 'Главная', end: true },
  { to: '/bikes', label: 'Велосипеды' },
]

export function Layout() {
  const { session, isAdmin, signOut } = useAuth()

  const navItems = [
    ...baseNavItems,
    ...(session?.role === 'customer'
      ? [{ to: '/account', label: 'Личный кабинет' }]
      : []),
    ...(isAdmin ? [{ to: '/admin', label: 'Админка' }] : []),
  ]

  return (
    <div className="app-shell">
      <header className="topbar">
        <NavLink to="/" className="brand">
          eBikeRental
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
            <button className="button button--ghost" type="button" onClick={signOut}>
              Выйти
            </button>
          </div>
        ) : (
          <NavLink to="/login" className="button button--ghost">
            Войти
          </NavLink>
        )}
      </header>
      <main className="main">
        <Outlet />
      </main>
      <footer className="footer muted">eBikeRental · аренда электровелосипедов</footer>
    </div>
  )
}
