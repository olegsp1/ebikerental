import { Link } from 'react-router-dom'
import { AdminRentalDealsSection } from '../features/rentals/AdminRentalDealsSection'

export function AdminRentalDealsPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Сделки аренды</h1>
          <p className="muted">
            Оформляйте аренду, отслеживайте подписание договора и акта выдачи, оплату,
            автоматические продления и завершение аренды по акту возврата.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminRentalDealsSection />
    </section>
  )
}
