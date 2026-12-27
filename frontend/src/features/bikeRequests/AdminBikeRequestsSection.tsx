import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { bikeRequestsApi } from '../../api/bikeRequests'
import { formatRubles } from '../bikes/bikeDisplay'
import { formatDateTime } from '../rentals/rentalDisplay'
import type { BikeRequest } from '../../types/bikeRequest'

export function AdminBikeRequestsSection() {
  const queryClient = useQueryClient()
  const [notice, setNotice] = useState<{
    tone: 'success' | 'error'
    text: string
  } | null>(null)
  const requestsQuery = useQuery({
    queryKey: ['admin-bike-requests'],
    queryFn: bikeRequestsApi.list,
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => bikeRequestsApi.remove(id),
    onMutate: () => {
      setNotice(null)
    },
    onSuccess: () => {
      setNotice({ tone: 'success', text: 'Заявка удалена.' })
      void queryClient.invalidateQueries({ queryKey: ['admin-bike-requests'] })
    },
    onError: (mutationError) => {
      setNotice({
        tone: 'error',
        text: `Не удалось удалить заявку: ${
          mutationError instanceof Error
            ? mutationError.message
            : 'неизвестная ошибка'
        }`,
      })
    },
  })

  function handleDelete(request: BikeRequest) {
    const clientLabel = request.userFullName || request.userPhone
    if (
      !window.confirm(
        `Удалить заявку клиента ${clientLabel} на велосипед «${request.bikeName}»?`,
      )
    ) {
      return
    }

    deleteMutation.mutate(request.id)
  }

  return (
    <section className="panel rentals-section">
      <div>
        <p className="eyebrow">Заявки на велосипеды</p>
        <h2>Все заявки клиентов</h2>
        <p className="muted">
          Клиенты подают заявки со страницы велосипеда. Нажмите «Оформить», чтобы
          перейти в сделки аренды с уже заполненными клиентом, велосипедом и сроком
          аренды.
        </p>
      </div>

      {notice && (
        <p className={notice.tone === 'success' ? 'success' : 'error'}>
          {notice.text}
        </p>
      )}

      {requestsQuery.isLoading && <p className="muted">Загрузка заявок…</p>}
      {requestsQuery.isError && (
        <p className="error">
          Не удалось загрузить заявки:{' '}
          {requestsQuery.error instanceof Error
            ? requestsQuery.error.message
            : 'неизвестная ошибка'}
        </p>
      )}
      {requestsQuery.data?.length === 0 && (
        <p className="muted">Заявок пока нет.</p>
      )}

      <div className="bike-request-list">
        {requestsQuery.data?.map((request) => (
          <article key={request.id} className="bike-request-row">
            <div className="bike-request-row__info">
              <strong>
                {request.userFullName || 'Без имени'} · {request.userPhone}
              </strong>
              <span className="muted">
                {request.bikeName} · инв. № {request.bikeInventoryNo} ·{' '}
                {formatRubles(request.bikeDailyPriceKop)} / день · {request.days} сут. ·{' '}
                {formatRubles(request.bikeDailyPriceKop * request.days)}
              </span>
            </div>
            <div className="bike-request-row__actions">
              <span className="muted bike-request-row__date">
                {formatDateTime(request.createdAt)}
              </span>
              <Link
                className="button"
                to={`/admin/rentals?userId=${encodeURIComponent(
                  request.userId,
                )}&bikeId=${encodeURIComponent(request.bikeId)}&days=${request.days}`}
                state={{
                  user: {
                    id: request.userId,
                    phone: request.userPhone,
                    fullName: request.userFullName,
                    email: null,
                  },
                }}
              >
                Оформить
              </Link>
              <button
                className="button button--danger"
                type="button"
                disabled={
                  deleteMutation.isPending &&
                  deleteMutation.variables === request.id
                }
                onClick={() => handleDelete(request)}
              >
                {deleteMutation.isPending &&
                deleteMutation.variables === request.id
                  ? 'Удаление…'
                  : 'Удалить'}
              </button>
            </div>
          </article>
        ))}
      </div>
    </section>
  )
}
