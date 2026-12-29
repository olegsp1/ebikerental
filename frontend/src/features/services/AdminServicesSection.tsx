import { useQuery } from '@tanstack/react-query'
import { servicesApi } from '../../api/services'
import type { ServiceStatus } from '../../types/service'

const statusLabels: Record<ServiceStatus, string> = {
  ok: 'Доступен',
  not_configured: 'Не настроен',
  emulator: 'Эмулятор',
  error: 'Ошибка',
}

const balanceFormatter = new Intl.NumberFormat('ru-RU', {
  style: 'currency',
  currency: 'RUB',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})

const checkedAtFormatter = new Intl.DateTimeFormat('ru-RU', {
  timeZone: 'Europe/Moscow',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hourCycle: 'h23',
})

function formatKopecks(kopecks: number): string {
  return balanceFormatter.format(kopecks / 100)
}

function formatCheckedAt(value: string): string {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : checkedAtFormatter.format(date)
}

export function AdminServicesSection() {
  const servicesQuery = useQuery({
    queryKey: ['admin', 'services'],
    queryFn: servicesApi.getOverview,
  })

  const data = servicesQuery.data

  return (
    <section className="panel admin-services">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Интеграции</p>
          <h2>Сервисы</h2>
          <p className="muted">
            Данные компании и текущие балансы Подпислона и sms.ru.
          </p>
        </div>
        <button
          className="button button--ghost"
          type="button"
          disabled={servicesQuery.isFetching}
          onClick={() => void servicesQuery.refetch()}
        >
          {servicesQuery.isFetching ? 'Обновление…' : 'Обновить'}
        </button>
      </div>

      {servicesQuery.isLoading ? (
        <p className="muted">Загрузка данных сервисов…</p>
      ) : servicesQuery.isError ? (
        <p className="error">
          Не удалось загрузить данные сервисов:{' '}
          {servicesQuery.error instanceof Error
            ? servicesQuery.error.message
            : 'неизвестная ошибка'}
        </p>
      ) : data ? (
        <>
          <div className="admin-services__grid">
            <article className="service-card">
              <div className="service-card__header">
                <h3>Подпислон</h3>
                <span
                  className={`service-status service-status--${data.podpislon.status}`}
                >
                  {statusLabels[data.podpislon.status]}
                </span>
              </div>

              {data.podpislon.status === 'ok' ? (
                <dl className="service-card__details">
                  <div>
                    <dt>Компания</dt>
                    <dd>{data.podpislon.companyName ?? '—'}</dd>
                  </div>
                  <div>
                    <dt>ИНН</dt>
                    <dd>{data.podpislon.inn ?? '—'}</dd>
                  </div>
                  <div>
                    <dt>КПП</dt>
                    <dd>{data.podpislon.kpp ?? '—'}</dd>
                  </div>
                  <div>
                    <dt>Остаток документов</dt>
                    <dd className="service-card__balance">
                      {data.podpislon.signingsBalance ?? '—'}
                    </dd>
                  </div>
                </dl>
              ) : (
                <p className="muted">
                  {data.podpislon.error ?? 'Данные недоступны.'}
                </p>
              )}
            </article>

            <article className="service-card">
              <div className="service-card__header">
                <h3>sms.ru</h3>
                <span
                  className={`service-status service-status--${data.smsRu.status}`}
                >
                  {statusLabels[data.smsRu.status]}
                </span>
              </div>

              {data.smsRu.status === 'ok' ? (
                <dl className="service-card__details">
                  <div>
                    <dt>Текущий баланс</dt>
                    <dd className="service-card__balance">
                      {data.smsRu.balanceKop === null
                        ? '—'
                        : formatKopecks(data.smsRu.balanceKop)}
                    </dd>
                  </div>
                </dl>
              ) : (
                <p className="muted">{data.smsRu.error ?? 'Данные недоступны.'}</p>
              )}
            </article>
          </div>

          <p className="muted admin-services__checked">
            Проверено: {formatCheckedAt(data.checkedAt)} (МСК)
          </p>
        </>
      ) : null}
    </section>
  )
}
