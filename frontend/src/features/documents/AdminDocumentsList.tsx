import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { documentsApi } from '../../api/documents'
import type { SignableDocument } from '../../types/document'
import { documentStatusLabels, formatDocumentDate } from './documentDisplay'

interface AdminDocumentsListProps {
  /**
   * `true` loads documents that were not signed within a day after creation.
   */
  hidden?: boolean
}

export function AdminDocumentsList({ hidden = false }: AdminDocumentsListProps) {
  const queryClient = useQueryClient()
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )

  const documentsQuery = useQuery({
    queryKey: ['admin', 'documents', hidden ? 'hidden' : 'visible'],
    queryFn: hidden ? documentsApi.listHidden : documentsApi.list,
  })

  const refreshMutation = useMutation({
    mutationFn: documentsApi.refresh,
    onSuccess: (document) => {
      setNotice({
        tone: 'success',
        text: `Статус обновлён: ${documentStatusLabels[document.status]}.`,
      })
      void queryClient.invalidateQueries({ queryKey: ['admin', 'documents'] })
    },
  })

  const downloadMutation = useMutation({
    mutationFn: async ({
      document,
      signed,
    }: {
      document: SignableDocument
      signed: boolean
    }) => {
      const blob = await documentsApi.downloadFile(document.id, signed)
      const url = URL.createObjectURL(blob)
      const link = window.document.createElement('a')
      link.href = url
      link.download = `${document.kind}-${document.id}${signed ? '-signed' : ''}.pdf`
      window.document.body.appendChild(link)
      link.click()
      link.remove()
      window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    },
  })

  const error = refreshMutation.error ?? downloadMutation.error

  return (
    <>
      {documentsQuery.isLoading && <span className="muted">Загрузка…</span>}

      {documentsQuery.isError && (
        <p className="error">
          Не удалось загрузить документы:{' '}
          {documentsQuery.error instanceof Error
            ? documentsQuery.error.message
            : 'неизвестная ошибка'}
        </p>
      )}

      {documentsQuery.data?.length === 0 && (
        <p className="muted">
          {hidden
            ? 'Нет скрытых договоров.'
            : 'Пока нет отправленных документов.'}
        </p>
      )}

      {error && (
        <p className="error">{error instanceof Error ? error.message : 'Неизвестная ошибка'}</p>
      )}

      {notice && (
        <p className={notice.tone === 'success' ? 'success' : 'error'}>{notice.text}</p>
      )}

      <div className="admin-document-list">
        {documentsQuery.data?.map((document) => (
          <article key={document.id} className="admin-document-row">
            <div className="admin-document-row__info">
              <strong>{document.kindLabel}</strong>
              <span className="muted">
                {document.userFullName || 'Без имени'} · {document.userPhone}
              </span>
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
              <button
                className="button button--ghost"
                type="button"
                disabled={
                  refreshMutation.isPending ||
                  document.status === 'signed' ||
                  document.status === 'cancelled'
                }
                onClick={() => {
                  setNotice(null)
                  refreshMutation.mutate(document.id)
                }}
              >
                Обновить статус
              </button>
              <button
                className="button button--ghost"
                type="button"
                disabled={downloadMutation.isPending}
                onClick={() => downloadMutation.mutate({ document, signed: false })}
              >
                Скачать PDF
              </button>
              {document.hasSignature && (
                <button
                  className="button button--ghost"
                  type="button"
                  disabled={downloadMutation.isPending}
                  onClick={() => downloadMutation.mutate({ document, signed: true })}
                >
                  Скачать подписанный
                </button>
              )}
            </div>
          </article>
        ))}
      </div>
    </>
  )
}
