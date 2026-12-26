import { Link } from 'react-router-dom'
import { AdminDocumentsList } from '../features/documents/AdminDocumentsList'

/**
 * Separate admin page with contracts that were not signed within a day after they were
 * created. They are hidden from the main documents list.
 */
export function AdminHiddenDocumentsPage() {
  return (
    <section className="panel documents-section">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Электронные документы</p>
          <h1>Скрытые договоры</h1>
        </div>
        <Link className="button button--ghost" to="/admin/documents">
          ← К документам
        </Link>
      </div>

      <p className="muted">
        Здесь показаны документы, которые не были подписаны в течение суток после
        создания. Подписанные документы остаются в основном списке.
      </p>

      <AdminDocumentsList hidden />
    </section>
  )
}
