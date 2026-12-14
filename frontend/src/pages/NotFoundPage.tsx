import { Link } from 'react-router-dom'

export function NotFoundPage() {
  return (
    <section className="auth-card panel">
      <p className="eyebrow">404</p>
      <h1>Страница не найдена</h1>
      <p className="muted">Проверьте адрес или вернитесь на главную.</p>
      <Link className="button" to="/">
        На главную
      </Link>
    </section>
  )
}
