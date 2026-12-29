import { useMutation, useQuery } from '@tanstack/react-query'
import { documentsApi } from '../../api/documents'
import type { SignableDocument } from '../../types/document'
import { documentStatusLabels, formatDocumentDate } from './documentDisplay'

export function AccountDocumentsSection() {
  const documentsQuery = useQuery({
    queryKey: ['account-documents'],
    queryFn: documentsApi.myList,
  })

  const downloadMutation = useMutation({
    mutationFn: async (document: SignableDocument) => {
      const blob = await documentsApi.downloadMySignedFile(document.id)
      const url = URL.createObjectURL(blob)
      const link = window.document.createElement('a')
      link.href = url
      link.download = `${document.kind}-${document.id}-signed.pdf`
      window.document.body.appendChild(link)
      link.click()
      link.remove()
      window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    },
  })

  if (documentsQuery.isLoading) {
    return <p className="muted">Загрузка документов…</p>
  }

  if (documentsQuery.isError) {
    return (
      <p className="error">
        Не удалось загрузить документы:{' '}
        {documentsQuery.error instanceof Error
          ? documentsQuery.error.message
          : 'неизвестная ошибка'}
      </p>
    )
  }

  if (!documentsQuery.data || documentsQuery.data.length === 0) {
    return (
      <p className="muted">
        Документы появятся здесь после оформления аренды.
      </p>
    )
  }

  return (
    <div className="account-documents">
      {downloadMutation.isError && (
        <p className="error">
          Не удалось скачать документ:{' '}
          {downloadMutation.error instanceof Error
            ? downloadMutation.error.message
            : 'неизвестная ошибка'}
        </p>
      )}

      <div className="admin-document-list">
        {documentsQuery.data.map((document) => (
          <article key={document.id} className="admin-document-row">
            <div className="admin-document-row__info">
              <strong>{document.kindLabel}</strong>
              <span className="muted">
                Создан: {formatDocumentDate(document.createdAt)}
                {document.signedAt
                  ? ` · Подписан: ${formatDocumentDate(document.signedAt)}`
                  : ''}
              </span>
            </div>

            <span className={`status-badge status-badge--${document.status}`}>
              {documentStatusLabels[document.status]}
            </span>

            <div className="admin-document-row__actions">
              {document.hasSignature && (
                <button
                  className="button button--ghost"
                  type="button"
                  disabled={downloadMutation.isPending}
                  onClick={() => downloadMutation.mutate(document)}
                >
                  Скачать подписанный
                </button>
              )}
            </div>
          </article>
        ))}
      </div>
    </div>
  )
}
