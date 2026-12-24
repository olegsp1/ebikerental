import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { documentsApi } from '../../api/documents'
import { rentalsApi } from '../../api/rentals'
import { formatRubles } from '../bikes/bikeDisplay'
import { useAdminBikes } from '../bikes/useBikes'
import { useActiveBatteries } from '../batteries/useBatteries'
import { RentalPaymentPanel } from './RentalPaymentPanel'
import {
  adminContractStatusKey,
  adminContractStatusLabel,
  dealStatusLabel,
  documentStatusLabel,
  formatDateOnly,
  isAwaitingContractReview,
  paymentStatusLabel,
  statusBadgeClass,
  todayIsoDate,
} from './rentalDisplay'
import type { AdminUser } from '../../types/document'
import type { CreateRentalDealPayload, RentalDeal } from '../../types/rental'

export function AdminRentalDealsSection() {
  const queryClient = useQueryClient()
  const [userSearch, setUserSearch] = useState('')
  const [selectedUser, setSelectedUser] = useState<AdminUser | null>(null)
  const [bikeId, setBikeId] = useState('')
  const [startDate, setStartDate] = useState(todayIsoDate)
  const [days, setDays] = useState('1')
  const [batteryIds, setBatteryIds] = useState<string[]>([])
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )
  const [lastDeal, setLastDeal] = useState<RentalDeal | null>(null)

  const usersQuery = useQuery({
    queryKey: ['admin-users', userSearch],
    queryFn: () => documentsApi.searchUsers(userSearch),
  })

  const bikesQuery = useAdminBikes(true)
  const batteriesQuery = useActiveBatteries(true)

  const dealsQuery = useQuery({
    queryKey: ['admin-rental-deals'],
    queryFn: rentalsApi.list,
  })

  const users = usersQuery.data ?? []
  const userOptions =
    selectedUser && !users.some((user) => user.id === selectedUser.id)
      ? [selectedUser, ...users]
      : users

  const bikes = (bikesQuery.data ?? []).filter(
    (bike) => bike.status === 'available' || bike.id === bikeId,
  )
  const activeBatteries = batteriesQuery.data ?? []
  const selectedBike = bikes.find((bike) => bike.id === bikeId)
  const selectedBatteries = activeBatteries.filter((battery) =>
    batteryIds.includes(battery.id),
  )
  const parsedDays = Number.parseInt(days, 10)
  const daysCount = Number.isFinite(parsedDays) && parsedDays > 0 ? parsedDays : 0
  const dailyTotalKop =
    (selectedBike?.dailyPriceKop ?? 0) +
    selectedBatteries.reduce((sum, battery) => sum + battery.dailyPriceKop, 0)
  const totalPreviewKop = dailyTotalKop * daysCount

  function toggleBattery(id: string, checked: boolean) {
    setBatteryIds((current) =>
      checked ? [...current, id] : current.filter((item) => item !== id),
    )
  }

  function invalidateDeals() {
    void queryClient.invalidateQueries({ queryKey: ['admin-rental-deals'] })
    void queryClient.invalidateQueries({ queryKey: ['bikes', 'admin'] })
  }

  const createMutation = useMutation({
    mutationFn: (payload: CreateRentalDealPayload) => rentalsApi.create(payload),
    onMutate: () => {
      setNotice(null)
      setLastDeal(null)
    },
    onSuccess: (deal) => {
      setLastDeal(deal)
      setBikeId('')
      setBatteryIds([])
      setNotice({
        tone: 'success',
        text: 'Сделка создана. QR-код и ссылка на оплату готовы.',
      })
      invalidateDeals()
    },
  })

  const refreshMutation = useMutation({
    mutationFn: rentalsApi.refresh,
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({
        tone: 'success',
        text: `Статус сделки обновлён: ${dealStatusLabel(deal.status)}.`,
      })
      invalidateDeals()
    },
  })

  const cancelMutation = useMutation({
    mutationFn: rentalsApi.cancel,
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({ tone: 'success', text: 'Сделка отменена.' })
      invalidateDeals()
    },
  })

  const confirmMutation = useMutation({
    mutationFn: rentalsApi.confirmPayment,
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({
        tone: 'success',
        text: 'Платёж подтверждён. Договор ожидает проверки.',
      })
      invalidateDeals()
    },
  })

  const openContractMutation = useMutation({
    mutationFn: async (deal: RentalDeal) => {
      const tab = window.open('', '_blank')
      if (tab) {
        tab.opener = null
      }

      const blob = await documentsApi.downloadFile(deal.documentId, false)
      const url = URL.createObjectURL(blob)

      if (tab) {
        tab.location.href = url
      } else {
        const link = window.document.createElement('a')
        link.href = url
        link.download = `rental-contract-${deal.documentId}.pdf`
        window.document.body.appendChild(link)
        link.click()
        link.remove()
      }

      window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
    },
  })

  const replaceContractMutation = useMutation({
    mutationFn: ({ dealId, file }: { dealId: string; file: File }) =>
      rentalsApi.replaceContract(dealId, file),
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({
        tone: 'success',
        text: 'Файл договора заменён. Проверьте его перед отправкой на подписание.',
      })
      invalidateDeals()
    },
  })

  const submitContractMutation = useMutation({
    mutationFn: rentalsApi.submitContract,
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({
        tone: 'success',
        text: 'Договор отправлен на подписание. Клиент получит SMS со ссылкой.',
      })
      invalidateDeals()
    },
  })

  const refreshDocumentMutation = useMutation({
    mutationFn: documentsApi.refresh,
    onSuccess: (document) => {
      setNotice({
        tone: 'success',
        text: `Статус договора обновлён: ${documentStatusLabel(document.status)}.`,
      })
      invalidateDeals()
      void queryClient.invalidateQueries({ queryKey: ['admin-documents'] })
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (!selectedUser || !bikeId) {
      return
    }

    const createDays = Number.parseInt(days, 10)
    createMutation.mutate({
      userId: selectedUser.id,
      bikeId,
      startDate: startDate || null,
      days: Number.isFinite(createDays) ? createDays : 1,
      batteryIds,
    })
  }

  const error =
    createMutation.error ??
    refreshMutation.error ??
    cancelMutation.error ??
    confirmMutation.error ??
    openContractMutation.error ??
    replaceContractMutation.error ??
    submitContractMutation.error ??
    refreshDocumentMutation.error

  return (
    <section className="panel rentals-section">
      <div>
        <p className="eyebrow">Сделки аренды</p>
        <h2>Оформить аренду и получить оплату</h2>
        <p className="muted">
          Выберите клиента и свободный велосипед. Система сформирует договор, ссылку на
          оплату и QR-код. После оплаты договор останется черновиком: проверьте его,
          при необходимости замените PDF и отправьте на подпись через Подпислон.
        </p>
      </div>

      <form className="form rentals-form" onSubmit={handleSubmit}>
        <div className="form-grid">
          <label>
            Поиск клиента
            <input
              value={userSearch}
              placeholder="Телефон или ФИО"
              onChange={(event) => setUserSearch(event.target.value)}
            />
          </label>

          <label>
            Клиент
            <select
              value={selectedUser?.id ?? ''}
              required
              onChange={(event) => {
                const user = userOptions.find(
                  (candidate) => candidate.id === event.target.value,
                )
                setSelectedUser(user ?? null)
              }}
            >
              <option value="">Выберите клиента</option>
              {userOptions.map((user) => (
                <option key={user.id} value={user.id}>
                  {user.fullName || user.phone} · {user.phone}
                </option>
              ))}
            </select>
          </label>

          <label>
            Велосипед
            <select
              value={bikeId}
              required
              onChange={(event) => setBikeId(event.target.value)}
            >
              <option value="">Выберите велосипед</option>
              {bikes.map((bike) => (
                <option key={bike.id} value={bike.id}>
                  {bike.name} · инв. № {bike.inventoryNo} ·{' '}
                  {formatRubles(bike.dailyPriceKop)} / день
                </option>
              ))}
            </select>
          </label>

          <label>
            Дата начала
            <input
              type="date"
              value={startDate}
              onChange={(event) => setStartDate(event.target.value)}
            />
          </label>

          <label>
            Срок, дней
            <input
              type="number"
              min="1"
              max="365"
              value={days}
              required
              onChange={(event) => setDays(event.target.value)}
            />
          </label>

          <fieldset className="battery-picker field-wide">
            <legend>Аккумуляторы</legend>
            <p className="muted">
              Выберите выдаваемые аккумуляторы: их посуточная стоимость добавляется к
              стоимости аренды и печатается в акте приёма-передачи.
            </p>

            {batteriesQuery.isLoading && <p className="muted">Загрузка…</p>}
            {batteriesQuery.isError && (
              <p className="error">
                Не удалось загрузить аккумуляторы:{' '}
                {batteriesQuery.error instanceof Error
                  ? batteriesQuery.error.message
                  : 'неизвестная ошибка'}
              </p>
            )}
            {!batteriesQuery.isLoading &&
              !batteriesQuery.isError &&
              activeBatteries.length === 0 && (
                <p className="muted">
                  Нет доступных аккумуляторов. Добавьте их в разделе «Велосипеды в
                  системе».
                </p>
              )}

            <div className="battery-options">
              {activeBatteries.map((battery) => (
                <label key={battery.id} className="battery-option">
                  <input
                    type="checkbox"
                    checked={batteryIds.includes(battery.id)}
                    onChange={(event) =>
                      toggleBattery(battery.id, event.target.checked)
                    }
                  />
                  <span>
                    <strong>
                      {battery.brand} {battery.name}
                    </strong>{' '}
                    · {battery.compatibleModels} ·{' '}
                    {formatRubles(battery.dailyPriceKop)} / день
                  </span>
                </label>
              ))}
            </div>
          </fieldset>
        </div>

        {selectedBike && daysCount > 0 && (
          <p className="rental-total">
            Итого: <strong>{formatRubles(totalPreviewKop)}</strong> ·{' '}
            {formatRubles(dailyTotalKop)} / день × {daysCount} сут.
            {selectedBatteries.length > 0 &&
              ` · аккумуляторов: ${selectedBatteries.length}`}
          </p>
        )}

        {bikesQuery.isLoading && <p className="muted">Загрузка велосипедов…</p>}
        {usersQuery.isError && (
          <p className="error">
            Не удалось загрузить клиентов:{' '}
            {usersQuery.error instanceof Error
              ? usersQuery.error.message
              : 'неизвестная ошибка'}
          </p>
        )}
        {bikesQuery.isError && (
          <p className="error">
            Не удалось загрузить велосипеды:{' '}
            {bikesQuery.error instanceof Error
              ? bikesQuery.error.message
              : 'неизвестная ошибка'}
          </p>
        )}
        {!bikesQuery.isLoading && bikes.length === 0 && (
          <p className="muted">Нет свободных велосипедов для новой аренды.</p>
        )}

        <div className="actions">
          <button
            className="button"
            type="submit"
            disabled={createMutation.isPending || !selectedUser || !bikeId}
          >
            {createMutation.isPending ? 'Создание…' : 'Создать сделку'}
          </button>
        </div>

        {error && (
          <p className="error">
            {error instanceof Error ? error.message : 'Неизвестная ошибка'}
          </p>
        )}
        {notice && (
          <p className={notice.tone === 'success' ? 'success' : 'error'}>
            {notice.text}
          </p>
        )}
      </form>

      {lastDeal && (
        <div className="panel rental-payment-card">
          <RentalPaymentPanel deal={lastDeal} />
        </div>
      )}

      <div className="page-heading">
        <h3>Все сделки</h3>
        {dealsQuery.isLoading && <span className="muted">Загрузка…</span>}
      </div>

      {dealsQuery.isError && (
        <p className="error">
          Не удалось загрузить сделки:{' '}
          {dealsQuery.error instanceof Error
            ? dealsQuery.error.message
            : 'неизвестная ошибка'}
        </p>
      )}
      {dealsQuery.data?.length === 0 && (
        <p className="muted">Сделок пока нет.</p>
      )}

      <div className="rental-deal-list">
        {dealsQuery.data?.map((deal) => {
          const awaitingReview = isAwaitingContractReview(deal)

          return (
            <article key={deal.id} className="rental-deal-row rental-deal-row--admin">
              <div className="rental-deal-row__header">
                <div className="rental-deal-row__customer">
                  <strong>{deal.userFullName || 'Без имени'}</strong>
                  <span className="muted">{deal.userPhone}</span>
                </div>
                <span className={statusBadgeClass(deal.status)}>
                  {dealStatusLabel(deal.status)}
                </span>
              </div>

              <div className="rental-deal-row__fields">
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Велосипед</span>
                  <span>
                    {deal.bikeName} · инв. № {deal.bikeInventoryNo}
                  </span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Период аренды</span>
                  <span>
                    {formatDateOnly(deal.periodStart)} —{' '}
                    {formatDateOnly(deal.periodEnd)} · {deal.days} сут.
                  </span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Сумма</span>
                  <span>{formatRubles(deal.amountKop)}</span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Оплата</span>
                  <span>
                    <span className={statusBadgeClass(deal.paymentStatus)}>
                      {paymentStatusLabel(deal.paymentStatus)}
                    </span>
                  </span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Договор</span>
                  <span>
                    <span className={statusBadgeClass(adminContractStatusKey(deal))}>
                      {adminContractStatusLabel(deal)}
                    </span>
                  </span>
                </div>
                {deal.batteries.length > 0 && (
                  <div className="rental-deal-field rental-deal-field--wide">
                    <span className="rental-deal-field__label">Аккумуляторы</span>
                    <span>
                      {deal.batteries
                        .map((battery) => `${battery.brand} ${battery.model}`)
                        .join(', ')}{' '}
                      · {formatRubles(deal.batteriesDailyPriceKop)} / день
                    </span>
                  </div>
                )}
              </div>

              <div className="rental-deal-row__actions">
                <button
                  className="button button--ghost"
                  type="button"
                  disabled={openContractMutation.isPending}
                  onClick={() => openContractMutation.mutate(deal)}
                >
                  Открыть договор
                </button>
                <button
                  className="button button--ghost"
                  type="button"
                  disabled={refreshMutation.isPending}
                  onClick={() => refreshMutation.mutate(deal.id)}
                >
                  Обновить
                </button>
                {deal.documentStatus === 'pending' && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={refreshDocumentMutation.isPending}
                    onClick={() => refreshDocumentMutation.mutate(deal.documentId)}
                  >
                    Проверить подпись
                  </button>
                )}
                {awaitingReview && (
                  <>
                    <label className="button button--ghost button--file">
                      Заменить PDF
                      <input
                        type="file"
                        accept="application/pdf"
                        style={{ display: 'none' }}
                        disabled={replaceContractMutation.isPending}
                        onChange={(event) => {
                          const file = event.target.files?.[0]
                          event.target.value = ''
                          if (file) {
                            replaceContractMutation.mutate({ dealId: deal.id, file })
                          }
                        }}
                      />
                    </label>
                    <button
                      className="button"
                      type="button"
                      disabled={submitContractMutation.isPending}
                      onClick={() => submitContractMutation.mutate(deal.id)}
                    >
                      {submitContractMutation.isPending
                        ? 'Отправка…'
                        : 'Отправить на подписание'}
                    </button>
                  </>
                )}
                {import.meta.env.DEV && deal.paymentStatus === 'pending' && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={confirmMutation.isPending}
                    onClick={() => confirmMutation.mutate(deal.id)}
                  >
                    Подтвердить оплату
                  </button>
                )}
                {deal.status === 'active' && deal.paymentStatus !== 'succeeded' && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={cancelMutation.isPending}
                    onClick={() => cancelMutation.mutate(deal.id)}
                  >
                    Отменить
                  </button>
                )}
              </div>
            </article>
          )
        })}
      </div>
    </section>
  )
}
