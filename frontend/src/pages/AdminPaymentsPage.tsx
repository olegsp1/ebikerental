import { Link } from 'react-router-dom'
import { AdminPaymentsSection } from '../features/payments/AdminPaymentsSection'

/**
 * Separate admin page with every payment, its renter/transport details and
 * manual receipt upload + email delivery controls.
 */
export function AdminPaymentsPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Оплаты и чеки</h1>
          <p className="muted">
            Все платежи по арендам с точным временем, данными арендатора и транспорта.
            Загрузите чек в PDF или изображении и отправьте его клиенту на email.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminPaymentsSection />
    </section>
  )
}
