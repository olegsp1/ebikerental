import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { paymentsApi } from '../../api/payments'
import { formatRubles } from '../bikes/bikeDisplay'
import { formatBatteryLabel } from '../batteries/batteryDisplay'
import {
  formatDateOnly,
  paymentStatusLabel,
  statusBadgeClass,
} from '../rentals/rentalDisplay'
import {
  formatExactMoscowDateTime,
  paymentTypeLabel,
  receiptKindLabel,
} from './paymentDisplay'
import type { AdminPayment } from '../../types/payment'

const ACCEPTED_RECEIPT_TYPES =
  'application/pdf,image/jpeg,image/png,image/webp,image/gif,image/bmp,image/heic,image/heif,.pdf,.jpg,.jpeg,.png,.webp,.gif,.bmp,.heic,.heif'

export function AdminPaymentsSection() {
  const paymentsQuery = useQuery({
    queryKey: ['admin', 'payments'],
    queryFn: paymentsApi.list,
  })

  if (paymentsQuery.isLoading) {
    return <p className="muted">Загрузка платежей…</p>
  }

  if (paymentsQuery.isError) {
    return (
      <p className="error">
        Не удалось загрузить платежи:{' '}
        {paymentsQuery.error instanceof Error
          ? paymentsQuery.error.message
          : 'неизвестная ошибка'}
      </p>
    )
  }

  const payments = paymentsQuery.data ?? []
  if (payments.length === 0) {
    return <p className="muted">Платежей пока нет.</p>
  }

  return (
    <section className="panel">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Все оплаты</p>
          <h2>Платежи и чеки</h2>
          <p className="muted">
            Точное время платежа, арендатор, транспорт, тип и сумма. Загрузите чек в PDF
            или изображении и отправьте его клиенту на email.
          </p>
        </div>
        <span className="muted">Всего: {payments.length}</span>
      </div>

      <div className="rental-deal-list">
        {payments.map((payment) => (
          <AdminPaymentRow key={payment.id} payment={payment} />
        ))}
      </div>
    </section>
  )
}

function AdminPaymentRow({ payment }: { payment: AdminPayment }) {
  const queryClient = useQueryClient()
  const [selectedFile, setSelectedFile] = useState<File | null>(null)
  const [fileInputKey, setFileInputKey] = useState(0)
  const [notice, setNotice] = useState<{
    tone: 'success' | 'error'
    text: string
  } | null>(null)

  function invalidatePayments() {
    void queryClient.invalidateQueries({ queryKey: ['admin', 'payments'] })
  }

  const uploadMutation = useMutation({
    mutationFn: (file: File) => paymentsApi.uploadReceipt(payment.id, file),
    onMutate: () => setNotice(null),
    onSuccess: () => {
      setSelectedFile(null)
      setFileInputKey((value) => value + 1)
      setNotice({ tone: 'success', text: 'Чек загружен.' })
      invalidatePayments()
    },
  })

  const sendMutation = useMutation({
    mutationFn: () => paymentsApi.sendReceipt(payment.id),
    onMutate: () => setNotice(null),
    onSuccess: () => {
      setNotice({
        tone: 'success',
        text: `Чек отправлен на ${payment.userEmail ?? 'email клиента'}.`,
      })
      invalidatePayments()
    },
  })

  const openReceiptMutation = useMutation({
    mutationFn: async () => {
      const tab = window.open('', '_blank')
      if (tab) {
        tab.opener = null
      }

      const blob = await paymentsApi.downloadReceipt(payment.id)
      const url = URL.createObjectURL(blob)

      if (tab) {
        tab.location.href = url
      } else {
        const link = window.document.createElement('a')
        link.href = url
        link.download = `receipt-${payment.id}`
        window.document.body.appendChild(link)
        link.click()
        link.remove()
      }

      window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
    },
  })

  function handleUpload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (!selectedFile) {
      return
    }

    uploadMutation.mutate(selectedFile)
  }

  const isBusy =
    uploadMutation.isPending ||
    sendMutation.isPending ||
    openReceiptMutation.isPending
  const error =
    uploadMutation.error ?? sendMutation.error ?? openReceiptMutation.error
  const canSend = payment.hasReceipt && Boolean(payment.userEmail)

  return (
    <article className="rental-deal-row rental-deal-row--admin">
      <div className="rental-deal-row__header">
        <div className="rental-deal-row__customer">
          <strong>{payment.userFullName || 'Без имени'}</strong>
          <span className="muted">
            {formatExactMoscowDateTime(payment.createdAt)} (МСК) ·{' '}
            {payment.userPhone}
          </span>
        </div>
        <div className="actions">
          <span className="status-badge status-badge--review">
            {paymentTypeLabel(payment.paymentType)}
          </span>
          <span className={statusBadgeClass(payment.status)}>
            {paymentStatusLabel(payment.status)}
          </span>
        </div>
      </div>

      <div className="rental-deal-row__fields">
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Время платежа (МСК)</span>
          <span>{formatExactMoscowDateTime(payment.createdAt)}</span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Время оплаты (МСК)</span>
          <span>{formatExactMoscowDateTime(payment.paidAt)}</span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Арендатор</span>
          <span>{payment.userFullName || '—'}</span>
          <span className="muted">{payment.userPhone}</span>
          <span className="muted">{payment.userEmail ?? 'Email не указан'}</span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Транспорт</span>
          <span>
            {payment.bikeName} · инв. № {payment.bikeInventoryNo}
            {payment.bikeSerialNo ? ` · серийный № ${payment.bikeSerialNo}` : ''}
          </span>
          {payment.batteries.length > 0 && (
            <span className="muted">
              Аккумуляторы:{' '}
              {payment.batteries.map(formatBatteryLabel).join(', ')}
            </span>
          )}
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Период оплаты</span>
          <span>
            {formatDateOnly(payment.periodStart)} — {formatDateOnly(payment.periodEnd)}
          </span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Тип платежа</span>
          <span>{paymentTypeLabel(payment.paymentType)}</span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Сумма</span>
          <span>
            <strong>{formatRubles(payment.amountKop)}</strong>
          </span>
        </div>
        <div className="rental-deal-field">
          <span className="rental-deal-field__label">Чек</span>
          <span>
            {payment.hasReceipt
              ? `Загружен${
                  payment.receiptContentType
                    ? ` (${receiptKindLabel(payment.receiptContentType)})`
                    : ''
                }`
              : 'Не загружен'}
          </span>
        </div>
      </div>

      <div className="rental-deal-row__actions">
        <form className="payment-receipt-form" onSubmit={handleUpload}>
          <label>
            <span className="muted">Файл чека (PDF или изображение)</span>
            <input
              key={fileInputKey}
              type="file"
              accept={ACCEPTED_RECEIPT_TYPES}
              onChange={(event) =>
                setSelectedFile(event.target.files?.[0] ?? null)
              }
            />
          </label>
          <button
            className="button button--ghost"
            type="submit"
            disabled={isBusy || !selectedFile}
          >
            {uploadMutation.isPending
              ? 'Загрузка…'
              : payment.hasReceipt
                ? 'Заменить чек'
                : 'Загрузить чек'}
          </button>
        </form>

        {payment.hasReceipt && (
          <button
            className="button button--ghost"
            type="button"
            disabled={isBusy}
            onClick={() => openReceiptMutation.mutate()}
          >
            Открыть чек
          </button>
        )}

        <button
          className="button"
          type="button"
          disabled={isBusy || !canSend}
          title={
            !payment.hasReceipt
              ? 'Сначала загрузите чек'
              : !payment.userEmail
                ? 'У клиента не указан email'
                : undefined
          }
          onClick={() => sendMutation.mutate()}
        >
          {sendMutation.isPending ? 'Отправка…' : 'Отправить чек на email'}
        </button>
      </div>

      {!payment.userEmail && (
        <p className="muted payment-row-notice">
          У клиента не указан email — отправка чека недоступна.
        </p>
      )}
      {!payment.hasReceipt && (
        <p className="muted payment-row-notice">
          Загрузите PDF или изображение чека, чтобы отправить его клиенту.
        </p>
      )}
      {error && (
        <p className="error payment-row-notice">
          {error instanceof Error ? error.message : 'Неизвестная ошибка'}
        </p>
      )}
      {notice && (
        <p
          className={
            notice.tone === 'success'
              ? 'success payment-row-notice'
              : 'error payment-row-notice'
          }
        >
          {notice.text}
        </p>
      )}
    </article>
  )
}
