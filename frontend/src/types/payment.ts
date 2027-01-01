export type AdminPaymentStatus = 'pending' | 'succeeded' | 'failed' | string

export type AdminPaymentType =
  | 'rental'
  | 'renewal'
  | 'deposit_hold'
  | 'deposit_release'
  | 'refund'
  | 'penalty'
  | string

export interface PaymentBattery {
  batteryId: string
  brand: string
  model: string
  number: string
  type: string
  compatibleModels: string
}

export interface AdminPayment {
  id: string
  rentalId: string
  userId: string
  userFullName: string
  userPhone: string
  userEmail: string | null
  bikeId: string
  bikeName: string
  bikeInventoryNo: string
  bikeSerialNo: string | null
  batteries: PaymentBattery[]
  periodStart: string | null
  periodEnd: string | null
  paymentType: AdminPaymentType
  amountKop: number
  status: AdminPaymentStatus
  createdAt: string
  paidAt: string | null
  providerTxId: string | null
  hasReceipt: boolean
  receiptContentType: string | null
}
