import { Link } from 'react-router-dom'
import { AdminPassportSection } from '../features/passport/AdminPassportSection'

export function AdminPassportPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Персональные данные</h1>
          <p className="muted">
            Дата рождения и паспортные данные клиентов для договора аренды. Паспортные
            данные хранятся только в зашифрованном виде.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminPassportSection />
    </section>
  )
}
