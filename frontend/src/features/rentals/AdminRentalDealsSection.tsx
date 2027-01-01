import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { documentsApi } from '../../api/documents'
import { passportApi } from '../../api/passport'
import { rentalsApi } from '../../api/rentals'
import { formatRubles } from '../bikes/bikeDisplay'
import { useAdminBikes } from '../bikes/useBikes'
import { useActiveBatteries } from '../batteries/useBatteries'
import { formatBatteryLabel } from '../batteries/batteryDisplay'
import { RentalPaymentPanel } from './RentalPaymentPanel'
import {
  currentTimeValue,
  dealStatusLabel,
  documentStatusLabel,
  formatDateOnly,
  formatTimeOnly,
  isReturnActPending,
  paymentMethodLabel,
  paymentStatusLabel,
  penaltyStatusLabel,
  returnStatusLabel,
  signingStatusKey,
  signingStatusLabel,
  sortRentalDealsByStatus,
  statusBadgeClass,
  todayIsoDate,
} from './rentalDisplay'
import type { AdminUser } from '../../types/document'
import type {
  CreateRentalDealPayload,
  FinishRentalDealPayload,
  RentalDeal,
  UpdateRentalNextPaymentPayload,
} from '../../types/rental'

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000'

interface RentalPrefillLocationState {
  user?: AdminUser
}

function parsePrefillDays(value: string | null) {
  const parsed = Number.parseInt(value ?? '', 10)
  return Number.isFinite(parsed) && parsed >= 1 && parsed <= 365
    ? String(parsed)
    : '1'
}

function isUnderage(birthDate: string | null | undefined): boolean {
  if (!birthDate) {
    return false
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(birthDate)
  if (!match) {
    return false
  }

  const birthYear = Number(match[1])
  const birthMonth = Number(match[2])
  const birthDay = Number(match[3])
  const today = todayIsoDate().split('-').map(Number)
  const age =
    today[0] -
    birthYear -
    (today[1] < birthMonth ||
    (today[1] === birthMonth && today[2] < birthDay)
      ? 1
      : 0)
  return age < 18
}

export function AdminRentalDealsSection() {
  const queryClient = useQueryClient()
  const [searchParams] = useSearchParams()
  const location = useLocation()
  const prefillUserId = searchParams.get('userId')
  const prefillBikeId = searchParams.get('bikeId')?.trim() ?? ''
  const locationUser =
    (location.state as RentalPrefillLocationState | null)?.user ?? null
  const prefillStateUser =
    prefillUserId && locationUser?.id === prefillUserId ? locationUser : null

  const [userSearch, setUserSearch] = useState('')
  const [selectedUserOverride, setSelectedUserOverride] = useState<
    AdminUser | null | undefined
  >(undefined)
  const [bikeId, setBikeId] = useState(prefillBikeId)
  const [startDate, setStartDate] = useState(todayIsoDate)
  const [days, setDays] = useState(() => parsePrefillDays(searchParams.get('days')))
  const [paymentMethod, setPaymentMethod] = useState<'sbp' | 'card'>('sbp')
  const [parentFullName, setParentFullName] = useState('')
  const [parentPhone, setParentPhone] = useState('')
  const [batteryIds, setBatteryIds] = useState<string[]>([])
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )
  const [lastDeal, setLastDeal] = useState<RentalDeal | null>(null)
  const [finishingDealId, setFinishingDealId] = useState<string | null>(null)
  const [returnDate, setReturnDate] = useState(todayIsoDate)
  const [returnTime, setReturnTime] = useState(currentTimeValue)
  const [returnCondition, setReturnCondition] = useState('')
  const [damageDescription, setDamageDescription] = useState('')

  const usersQuery = useQuery({
    queryKey: ['admin-users', userSearch],
    queryFn: () => documentsApi.searchUsers(userSearch),
  })

  const prefillProfileQuery = useQuery({
    queryKey: ['admin', 'passport', prefillUserId],
    queryFn: () => passportApi.getForUser(prefillUserId!),
    enabled: Boolean(prefillUserId) && !prefillStateUser,
  })

  const prefillProfile = prefillProfileQuery.data
  const prefillUser =
    prefillStateUser ??
    (prefillUserId && prefillProfile
      ? {
          id: prefillProfile.userId,
          phone: prefillProfile.phone,
          fullName: prefillProfile.fullName,
          email: prefillProfile.email,
        }
      : null)
  const selectedUser =
    selectedUserOverride !== undefined ? selectedUserOverride : prefillUser

  const selectedUserPassportQuery = useQuery({
    queryKey: ['admin', 'passport', selectedUser?.id],
    queryFn: () => passportApi.getForUser(selectedUser!.id),
    enabled: selectedUser !== null,
  })

  const bikesQuery = useAdminBikes(true)
  const batteriesQuery = useActiveBatteries(true)

  const dealsQuery = useQuery({
    queryKey: ['admin-rental-deals'],
    queryFn: rentalsApi.list,
    refetchInterval: (query) =>
      query.state.data?.some(
        (deal) =>
          deal.penalty?.paymentStatus === 'pending' ||
          (deal.status === 'active' &&
            (deal.paymentStatus === 'pending' ||
              deal.paymentStatus === 'missing' ||
              deal.documentStatus === 'pending' ||
              deal.handoverDocumentStatus === 'pending' ||
              deal.parentalConsentStatus === 'pending' ||
              (deal.parentalConsentSigned &&
                (deal.documentStatus === 'draft' ||
                  deal.handoverDocumentStatus === 'draft')) ||
              deal.returnDocumentStatus === 'pending' ||
              (deal.paymentStatus === 'succeeded' && !deal.cardLinked))),
      )
        ? 5000
        : false,
  })

  const lastDealView = lastDeal
    ? dealsQuery.data?.find((deal) => deal.id === lastDeal.id) ?? lastDeal
    : null
  const sortedDeals = sortRentalDealsByStatus(dealsQuery.data ?? [])

  const users = usersQuery.data ?? []
  const userOptions =
    selectedUser && !users.some((user) => user.id === selectedUser.id)
      ? [selectedUser, ...users]
      : users
  const requiredPassportUser =
    selectedUser &&
    selectedUserPassportQuery.data &&
    !selectedUserPassportQuery.data.hasPassportData
      ? selectedUser
      : null
  const selectedUserIsUnderage = selectedUser
    ? isUnderage(selectedUserPassportQuery.data?.birthDate)
    : false
  const parentFieldsIncomplete =
    selectedUserIsUnderage &&
    (parentFullName.trim().length === 0 || parentPhone.trim().length === 0)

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

  function startFinishing(deal: RentalDeal) {
    setFinishingDealId(deal.id)
    setReturnDate(todayIsoDate())
    setReturnTime(currentTimeValue())
    setReturnCondition('')
    setDamageDescription('')
    setNotice(null)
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
        text:
          deal.parentalConsentRequired && !deal.parentalConsentSigned
            ? 'Сделка создана. Согласие законного представителя отправлено родителю на подписание. Договор и акт приёма-передачи будут отправлены клиенту после подписания согласия.'
            : deal.documentSigned
              ? 'Сделка создана. Ранее подписанный рамочный договор переиспользован; клиенту на подписание отправлен только акт приёма-передачи. Оплата появится после его подписания.'
              : 'Сделка создана. Договор и акт приёма-передачи отправлены клиенту на подписание. Оплата появится после подписания обоих документов.',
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
        text: `Статус сделки обновлён: ${dealStatusLabel(deal.status)}, документы — ${signingStatusLabel(deal)}, оплата — ${paymentStatusLabel(deal.paymentStatus)}.`,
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
      setFinishingDealId(null)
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
        text: 'Платёж подтверждён. Способ оплаты сохранён для автоматического продления аренды.',
      })
      invalidateDeals()
    },
  })

  const retryPaymentMutation = useMutation({
    mutationFn: rentalsApi.retryPayment,
    onSuccess: (deal) => {
      setLastDeal(deal)
      setNotice({
        tone: 'success',
        text: 'Создана новая ссылка на оплату. Откройте её или отправьте клиенту.',
      })
      invalidateDeals()
    },
  })

  const penaltyPaymentMutation = useMutation({
    mutationFn: rentalsApi.createPenaltyPayment,
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setNotice({
        tone: 'success',
        text: 'Создана отдельная ссылка на оплату неустойки. Откройте её или отправьте клиенту.',
      })
      invalidateDeals()
    },
  })

  const updateNextPaymentMutation = useMutation({
    mutationFn: ({
      dealId,
      payload,
    }: {
      dealId: string
      payload: UpdateRentalNextPaymentPayload
    }) => rentalsApi.updateNextPayment(dealId, payload),
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      queryClient.setQueryData<RentalDeal[]>(['admin-rental-deals'], (current) =>
        current?.map((item) => (item.id === deal.id ? deal : item)),
      )
      invalidateDeals()
    },
  })

  const finishMutation = useMutation({
    mutationFn: ({ dealId, payload }: { dealId: string; payload: FinishRentalDealPayload }) =>
      rentalsApi.finish(dealId, payload),
    onSuccess: (deal) => {
      if (lastDeal?.id === deal.id) {
        setLastDeal(deal)
      }
      setFinishingDealId(null)
      setNotice({
        tone: 'success',
        text: 'Акт возврата отправлен клиенту на подписание. Автопродление приостановлено; аренда завершится и велосипед освободится только после подписания акта.',
      })
      invalidateDeals()
    },
  })

  const openDocumentMutation = useMutation({
    mutationFn: async ({
      documentId,
      signed,
      fileName,
    }: {
      documentId: string
      signed: boolean
      fileName: string
    }) => {
      const tab = window.open('', '_blank')
      if (tab) {
        tab.opener = null
      }

      const blob = await documentsApi.downloadFile(documentId, signed)
      const url = URL.createObjectURL(blob)

      if (tab) {
        tab.location.href = url
      } else {
        const link = window.document.createElement('a')
        link.href = url
        link.download = `${fileName}-${documentId}.pdf`
        window.document.body.appendChild(link)
        link.click()
        link.remove()
      }

      window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (!selectedUser || !bikeId || parentFieldsIncomplete) {
      return
    }

    const createDays = Number.parseInt(days, 10)
    createMutation.mutate({
      userId: selectedUser.id,
      bikeId,
      startDate: startDate || null,
      days: Number.isFinite(createDays) ? createDays : 1,
      batteryIds,
      paymentMethod,
      parentFullName: selectedUserIsUnderage ? parentFullName.trim() : null,
      parentPhone: selectedUserIsUnderage ? parentPhone.trim() : null,
    })
  }

  function handleFinishSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (!finishingDealId) {
      return
    }

    finishMutation.mutate({
      dealId: finishingDealId,
      payload: {
        actualReturnDate: returnDate,
        actualReturnTime: returnTime,
        returnCondition,
        damageDescription,
      },
    })
  }

  const error =
    createMutation.error ??
    refreshMutation.error ??
    cancelMutation.error ??
    confirmMutation.error ??
    retryPaymentMutation.error ??
    penaltyPaymentMutation.error ??
    updateNextPaymentMutation.error ??
    finishMutation.error ??
    openDocumentMutation.error

  return (
    <section className="panel rentals-section">
      <div>
        <p className="eyebrow">Сделки аренды</p>
        <h2>Оформить аренду и сопровождать оплату</h2>
        <p className="muted">
          Выберите клиента и свободный велосипед. Система сформирует и отправит на
          подписание рамочный договор и акт приёма-передачи. После подписания обоих
          документов клиент получит ссылку и QR-код для первой оплаты через СБП (по
          умолчанию) или банковской картой и привязку способа оплаты для автоматического
          продления. Если клиент уже подписывал рамочный договор, при повторной аренде он
          не отправляется повторно — подписывается только новый акт приёма-передачи. По
          окончании аренды заполните данные возврата и отправьте акт возврата на
          подписание.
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
                setSelectedUserOverride(user ?? null)
                setParentFullName('')
                setParentPhone('')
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
            Срок периода, дней
            <input
              type="number"
              min="1"
              max="365"
              value={days}
              required
              onChange={(event) => setDays(event.target.value)}
            />
          </label>

          <label>
            Способ оплаты
            <select
              value={paymentMethod}
              onChange={(event) =>
                setPaymentMethod(event.target.value === 'card' ? 'card' : 'sbp')
              }
            >
              <option value="sbp">СБП (по умолчанию)</option>
              <option value="card">Банковская карта</option>
            </select>
          </label>

          {selectedUserIsUnderage && (
            <>
              <label>
                ФИО законного представителя
                <input
                  value={parentFullName}
                  required
                  maxLength={255}
                  placeholder="Фамилия Имя Отчество"
                  onChange={(event) => setParentFullName(event.target.value)}
                />
              </label>

              <label>
                Телефон законного представителя
                <input
                  type="tel"
                  value={parentPhone}
                  required
                  placeholder="+7 999 000-00-00"
                  onChange={(event) => setParentPhone(event.target.value)}
                />
              </label>
            </>
          )}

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
                    <strong>{formatBatteryLabel(battery)}</strong> ·{' '}
                    {battery.compatibleModels} ·{' '}
                    {formatRubles(battery.dailyPriceKop)} / день
                  </span>
                </label>
              ))}
            </div>
          </fieldset>
        </div>

        {selectedUserIsUnderage && (
          <p className="muted">
            Клиенту ещё не исполнилось 18 лет. Укажите ФИО и телефон законного
            представителя: ему первому отправится согласие на подписание. Договор и акт
            приёма-передачи будут отправлены клиенту только после подписания согласия.
          </p>
        )}

        {requiredPassportUser && (
          <div className="rental-passport-warning" role="alert">
            <div>
              <strong>Паспортные данные не заполнены</strong>
              <p className="muted">
                У клиента {requiredPassportUser.fullName || requiredPassportUser.phone} не
                заполнены дата рождения и паспортные данные. Заполните их перед
                формированием договора.
              </p>
            </div>
            <Link
              className="button"
              to={`/admin/passport?userId=${encodeURIComponent(requiredPassportUser.id)}`}
              state={{ user: requiredPassportUser }}
            >
              Перейти к заполнению
            </Link>
          </div>
        )}

        {selectedBike && daysCount > 0 && (
          <p className="rental-total">
            Стоимость периода: <strong>{formatRubles(totalPreviewKop)}</strong> ·{' '}
            {formatRubles(dailyTotalKop)} / день × {daysCount} сут.
            {selectedBatteries.length > 0 &&
              ` · аккумуляторов: ${selectedBatteries.length}`}
            <span className="muted">
              {' '}
              · при продлении списывается та же сумма за следующие {daysCount} сут.
            </span>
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
            disabled={
              createMutation.isPending ||
              !selectedUser ||
              !bikeId ||
              parentFieldsIncomplete
            }
          >
            {createMutation.isPending ? 'Создание…' : 'Создать сделку и отправить документы'}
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

      {lastDealView && (
        <div className="panel rental-payment-card">
          <RentalPaymentPanel
            deal={lastDealView}
            onRetryPayment={() => retryPaymentMutation.mutate(lastDealView.id)}
            retrying={retryPaymentMutation.isPending}
            onPayPenalty={() => penaltyPaymentMutation.mutate(lastDealView.id)}
            payingPenalty={
              penaltyPaymentMutation.isPending &&
              penaltyPaymentMutation.variables === lastDealView.id
            }
          />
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
      {dealsQuery.data?.length === 0 && <p className="muted">Сделок пока нет.</p>}

      <div className="rental-deal-list">
        {sortedDeals.map((deal) => {
          const hasContract =
            Boolean(deal.documentId) && deal.documentId !== EMPTY_GUID
          const canCancel =
            deal.status === 'active' &&
            deal.paymentStatus !== 'succeeded' &&
            !deal.cardLinked
          const consentSatisfied =
            !deal.parentalConsentRequired || deal.parentalConsentSigned
          const isFinishing = finishingDealId === deal.id
          const isBusy =
            refreshMutation.isPending ||
            cancelMutation.isPending ||
            confirmMutation.isPending ||
            retryPaymentMutation.isPending ||
            penaltyPaymentMutation.isPending ||
            updateNextPaymentMutation.isPending ||
            finishMutation.isPending ||
            openDocumentMutation.isPending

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
                    {formatDateOnly(deal.rentalPeriodStart)} —{' '}
                    {formatDateOnly(deal.rentalPeriodEnd)} · {deal.days} сут.
                  </span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Текущий период оплаты</span>
                  <span>
                    {formatDateOnly(deal.periodStart)} —{' '}
                    {formatDateOnly(deal.periodEnd)}
                  </span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Сумма периода</span>
                  <span>{formatRubles(deal.amountKop)}</span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Документы</span>
                  <span>
                    <span className={statusBadgeClass(signingStatusKey(deal))}>
                      {signingStatusLabel(deal)}
                    </span>
                  </span>
                </div>
                {(deal.parentalConsentRequired || deal.parentalConsentStatus) && (
                  <div className="rental-deal-field">
                    <span className="rental-deal-field__label">
                      Согласие законного представителя
                    </span>
                    <span>
                      {deal.parentalConsentStatus ? (
                        <span className={statusBadgeClass(deal.parentalConsentStatus)}>
                          {documentStatusLabel(deal.parentalConsentStatus)}
                        </span>
                      ) : (
                        <span className="muted">—</span>
                      )}
                      {deal.parentFullName && (
                        <span className="muted"> · {deal.parentFullName}</span>
                      )}
                      {deal.parentalConsentValidUntil && (
                        <span className="muted">
                          {' '}
                          · действует до {formatDateOnly(deal.parentalConsentValidUntil)}
                        </span>
                      )}
                    </span>
                  </div>
                )}
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Оплата</span>
                  <span>
                    <span className={statusBadgeClass(deal.paymentStatus)}>
                      {paymentStatusLabel(deal.paymentStatus)}
                    </span>
                  </span>
                </div>
                {deal.penalty && (
                  <div className="rental-deal-field">
                    <span className="rental-deal-field__label">
                      Неустойка за просрочку
                    </span>
                    <span>
                      {deal.penalty.outstandingDays > 0
                        ? `${formatRubles(deal.penalty.outstandingAmountKop)} · ${deal.penalty.outstandingDays} дн.`
                        : `Оплачено ${formatRubles(deal.penalty.paidAmountKop)}`}{' '}
                      <span
                        className={statusBadgeClass(
                          deal.penalty.paymentStatus === 'none' ||
                            deal.penalty.paymentStatus === 'accruing'
                            ? 'pending'
                            : deal.penalty.paymentStatus,
                        )}
                      >
                        {penaltyStatusLabel(deal.penalty.paymentStatus)}
                      </span>
                    </span>
                  </div>
                )}
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Способ оплаты</span>
                  <span>{paymentMethodLabel(deal.paymentMethod)}</span>
                </div>
                <div className="rental-deal-field">
                  <span className="rental-deal-field__label">Автопродление</span>
                  <span>
                    {isReturnActPending(deal)
                      ? 'Приостановлено до подписания акта возврата'
                      : deal.cardLinked
                        ? deal.paymentMethod === 'sbp'
                          ? 'Счёт СБП привязан'
                          : deal.cardMask
                            ? `Карта ${deal.cardMask}`
                            : 'Карта привязана'
                        : deal.status === 'active'
                          ? deal.paymentMethod === 'sbp'
                            ? 'Счёт СБП не привязан'
                            : 'Карта не привязана'
                          : 'Остановлено'}
                    {deal.nextPaymentDue &&
                      deal.status === 'active' &&
                      !isReturnActPending(deal) && (
                        <span className="muted">
                          {' '}
                          · следующее списание {formatDateOnly(deal.nextPaymentDue)}
                        </span>
                      )}
                  </span>
                </div>
                {deal.status === 'active' &&
                  !deal.cardLinked &&
                  deal.nextPaymentDue && (
                    <div className="rental-deal-field rental-deal-field--wide rental-next-payment">
                      <span className="rental-deal-field__label">
                        Привязка способа оплаты
                      </span>
                      <div className="rental-next-payment__controls">
                        <label className="rental-next-payment__checkbox">
                          <input
                            type="checkbox"
                            checked={deal.linkMethodOnNextPayment}
                            disabled={isBusy}
                            onChange={(event) =>
                              updateNextPaymentMutation.mutate({
                                dealId: deal.id,
                                payload: {
                                  linkMethodOnNextPayment: event.target.checked,
                                  paymentMethod:
                                    deal.paymentMethod === 'sbp' ? 'sbp' : 'card',
                                },
                              })
                            }
                          />
                          <span>
                            Привязать способ оплаты при следующей оплате
                          </span>
                        </label>
                        <label className="rental-next-payment__method">
                          <span className="muted">Способ следующей оплаты</span>
                          <select
                            value={deal.paymentMethod === 'sbp' ? 'sbp' : 'card'}
                            disabled={isBusy}
                            onChange={(event) =>
                              updateNextPaymentMutation.mutate({
                                dealId: deal.id,
                                payload: {
                                  linkMethodOnNextPayment:
                                    deal.linkMethodOnNextPayment,
                                  paymentMethod:
                                    event.target.value === 'sbp' ? 'sbp' : 'card',
                                },
                              })
                            }
                          >
                            <option value="card">Банковская карта</option>
                            <option value="sbp">СБП</option>
                          </select>
                        </label>
                      </div>
                      {deal.linkMethodOnNextPayment && (
                        <span className="muted">
                          Следующая оплата будет создана с привязкой выбранного
                          способа для автопродления.
                        </span>
                      )}
                    </div>
                  )}
                {deal.returnDocumentStatus && (
                  <>
                    <div className="rental-deal-field">
                      <span className="rental-deal-field__label">Возврат</span>
                      <span>
                        {formatDateOnly(deal.actualReturnDate)}{' '}
                        {formatTimeOnly(deal.actualReturnTime)}
                      </span>
                    </div>
                    <div className="rental-deal-field">
                      <span className="rental-deal-field__label">Акт возврата</span>
                      <span>
                        <span className={statusBadgeClass(deal.returnDocumentStatus)}>
                          {returnStatusLabel(deal)}
                        </span>
                      </span>
                    </div>
                  </>
                )}
                {deal.returnCondition && (
                  <div className="rental-deal-field rental-deal-field--wide">
                    <span className="rental-deal-field__label">
                      Состояние имущества при возврате
                    </span>
                    <span>{deal.returnCondition}</span>
                  </div>
                )}
                {deal.damageDescription && (
                  <div className="rental-deal-field rental-deal-field--wide">
                    <span className="rental-deal-field__label">
                      Повреждения, неисправности и утраты
                    </span>
                    <span>{deal.damageDescription}</span>
                  </div>
                )}
                {deal.batteries.length > 0 && (
                  <div className="rental-deal-field rental-deal-field--wide">
                    <span className="rental-deal-field__label">Аккумуляторы</span>
                    <span>
                      {deal.batteries.map(formatBatteryLabel).join(', ')}{' '}
                      · {formatRubles(deal.batteriesDailyPriceKop)} / день
                    </span>
                  </div>
                )}
              </div>

              <div className="rental-deal-row__actions">
                {deal.parentalConsentDocumentId && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() =>
                      openDocumentMutation.mutate({
                        documentId: deal.parentalConsentDocumentId!,
                        signed: deal.parentalConsentSigned,
                        fileName: 'parental-consent',
                      })
                    }
                  >
                    Открыть согласие
                  </button>
                )}
                {hasContract && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() =>
                      openDocumentMutation.mutate({
                        documentId: deal.documentId,
                        signed: deal.documentSigned,
                        fileName: 'framework-contract',
                      })
                    }
                  >
                    Открыть договор
                  </button>
                )}
                {deal.handoverDocumentId && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() =>
                      openDocumentMutation.mutate({
                        documentId: deal.handoverDocumentId!,
                        signed: deal.handoverDocumentSigned,
                        fileName: 'handover-act',
                      })
                    }
                  >
                    Открыть акт выдачи
                  </button>
                )}
                {deal.returnDocumentId && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() =>
                      openDocumentMutation.mutate({
                        documentId: deal.returnDocumentId!,
                        signed: deal.returnDocumentSigned,
                        fileName: 'return-act',
                      })
                    }
                  >
                    Открыть акт возврата
                  </button>
                )}
                <button
                  className="button button--ghost"
                  type="button"
                  disabled={isBusy}
                  onClick={() => refreshMutation.mutate(deal.id)}
                >
                  Обновить статус
                </button>
                {import.meta.env.DEV && deal.paymentStatus === 'pending' && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() => confirmMutation.mutate(deal.id)}
                  >
                    Подтвердить оплату
                  </button>
                )}
                {deal.paymentStatus === 'failed' &&
                  deal.status === 'active' &&
                  consentSatisfied && (
                    <button
                      className="button button--ghost"
                      type="button"
                      disabled={isBusy}
                      onClick={() => retryPaymentMutation.mutate(deal.id)}
                    >
                      Повторить оплату
                    </button>
                  )}
                {deal.penalty &&
                  deal.penalty.isFixed &&
                  deal.penalty.outstandingDays > 0 &&
                  deal.penalty.paymentStatus === 'pending' &&
                  deal.penalty.paymentUrl && (
                    <a
                      className="button button--ghost"
                      href={deal.penalty.paymentUrl}
                      target="_blank"
                      rel="noreferrer"
                    >
                      Ссылка на оплату неустойки
                    </a>
                  )}
                {deal.penalty &&
                  deal.penalty.isFixed &&
                  deal.penalty.outstandingDays > 0 &&
                  !(
                    deal.penalty.paymentStatus === 'pending' &&
                    deal.penalty.paymentUrl
                  ) && (
                    <button
                      className="button button--ghost"
                      type="button"
                      disabled={isBusy}
                      onClick={() => penaltyPaymentMutation.mutate(deal.id)}
                    >
                      {penaltyPaymentMutation.isPending &&
                      penaltyPaymentMutation.variables === deal.id
                        ? 'Создание ссылки…'
                        : deal.penalty.paymentStatus === 'failed'
                          ? 'Повторить оплату неустойки'
                          : 'Оплатить неустойку'}
                    </button>
                  )}
                {canCancel && (
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={isBusy}
                    onClick={() => cancelMutation.mutate(deal.id)}
                  >
                    Отменить
                  </button>
                )}
                {deal.status === 'active' && !deal.returnDocumentId && (
                  <button
                    className="button"
                    type="button"
                    disabled={isBusy || !consentSatisfied}
                    title={
                      !consentSatisfied
                        ? 'Сначала необходимо подписание согласия законного представителя'
                        : undefined
                    }
                    onClick={() =>
                      isFinishing ? setFinishingDealId(null) : startFinishing(deal)
                    }
                  >
                    {isFinishing ? 'Скрыть форму возврата' : 'Закончить аренду'}
                  </button>
                )}
              </div>

              {isFinishing && (
                <form className="rental-finish-form" onSubmit={handleFinishSubmit}>
                  <div>
                    <strong>Возврат имущества</strong>
                    <p className="muted">
                      Автопродление приостанавливается, а акт возврата с указанными
                      данными отправится клиенту на подписание. Аренда завершится и
                      велосипед освободится только после подписания акта. Если акт не
                      будет подписан в течение часа, он будет удалён, а аренда
                      продолжится.
                    </p>
                  </div>
                  <div className="form-grid">
                    <label>
                      Дата фактического возврата
                      <input
                        type="date"
                        max={todayIsoDate()}
                        value={returnDate}
                        required
                        onChange={(event) => setReturnDate(event.target.value)}
                      />
                    </label>
                    <label>
                      Время фактического возврата
                      <input
                        type="time"
                        value={returnTime}
                        required
                        onChange={(event) => setReturnTime(event.target.value)}
                      />
                    </label>
                    <label className="field-wide">
                      Состояние имущества при возврате
                      <textarea
                        rows={2}
                        maxLength={2000}
                        value={returnCondition}
                        required
                        placeholder="Например: без видимых повреждений, комплектация полная"
                        onChange={(event) => setReturnCondition(event.target.value)}
                      />
                    </label>
                    <label className="field-wide">
                      Описание повреждений, неисправностей и утрат
                      <textarea
                        rows={2}
                        maxLength={2000}
                        value={damageDescription}
                        placeholder="Если повреждений нет — «Нет» или оставьте пустым"
                        onChange={(event) => setDamageDescription(event.target.value)}
                      />
                    </label>
                  </div>
                  <div className="actions">
                    <button
                      className="button"
                      type="submit"
                      disabled={finishMutation.isPending}
                    >
                      {finishMutation.isPending
                        ? 'Отправка акта…'
                        : 'Отправить акт возврата'}
                    </button>
                    <button
                      className="button button--ghost"
                      type="button"
                      disabled={finishMutation.isPending}
                      onClick={() => setFinishingDealId(null)}
                    >
                      Отмена
                    </button>
                  </div>
                </form>
              )}
            </article>
          )
        })}
      </div>
    </section>
  )
}
