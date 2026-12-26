import { Link } from 'react-router-dom'
import { AdminDocumentsSection } from '../features/documents/AdminDocumentsSection'

export function AdminDocumentsPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Электронные документы</h1>
          <p className="muted">
            Загрузка PDF и отправка их клиентам на подпись через Подпислон, а также
            список отправленных документов и их статусов.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminDocumentsSection />
    </section>
  )
}
