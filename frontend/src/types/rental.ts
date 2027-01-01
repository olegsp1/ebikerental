export type RentalDealStatus = 'active' | 'finished' | 'cancelled' | 'disputed' | string

export type RentalPaymentStatus =
  | 'pending'
  | 'succeeded'
  | 'failed'
  | 'missing'
  | string

export type RentalPaymentMethod = 'sbp' | 'card' | string

export type RentalDocumentStatus =
  | 'draft'
  | 'pending'
  | 'signed'
  | 'expired'
  | 'cancelled'
  | 'missing'
  | string

export interface RentalBattery {
  batteryId: string
  brand: string
  model: string
  number: string
  type: string
  compatibleModels: string
  dailyPriceKop: number
  valueKop: number
  lossPenaltyKop: number
}

export interface RentalPenalty {
  accruedDays: number
  paidDays: number
  outstandingDays: number
  accruedAmountKop: number
  paidAmountKop: number
  outstandingAmountKop: number
  periodStart: string
  periodEnd: string
  paymentId: string | null
  paymentStatus: 'none' | 'pending' | 'succeeded' | 'failed' | string
  paymentMethod: RentalPaymentMethod
  paymentUrl: string | null
  qrCodeDataUrl: string | null
  paidAt: string | null
  isFixed: boolean
}

export interface RentalDeal {
  id: string
  userId: string
  userFullName: string
  userPhone: string
  bikeId: string
  bikeName: string
  bikeInventoryNo: string
  periodStart: string
  periodEnd: string
  rentalPeriodStart: string
  rentalPeriodEnd: string
  days: number
  dailyPriceKop: number
  amountKop: number
  depositKop: number
  createdAt: string
  status: RentalDealStatus
  paymentId: string
  paymentStatus: RentalPaymentStatus
  paymentMethod: RentalPaymentMethod
  paymentUrl: string | null
  qrCodeDataUrl: string | null
  cardMask: string | null
  cardLinked: boolean
  linkMethodOnNextPayment: boolean
  nextPaymentDue: string | null
  documentId: string
  documentStatus: RentalDocumentStatus
  documentSigned: boolean
  handoverDocumentId: string | null
  handoverDocumentStatus: RentalDocumentStatus | null
  handoverDocumentSigned: boolean
  parentalConsentDocumentId: string | null
  parentalConsentStatus: RentalDocumentStatus | null
  parentalConsentSigned: boolean
  parentalConsentRequired: boolean
  parentalConsentValidUntil: string | null
  parentFullName: string | null
  returnDocumentId: string | null
  returnDocumentStatus: RentalDocumentStatus | null
  returnDocumentSigned: boolean
  actualReturnDate: string | null
  actualReturnTime: string | null
  returnCondition: string | null
  damageDescription: string | null
  batteries: RentalBattery[]
  batteriesDailyPriceKop: number
  penalty: RentalPenalty | null
}

export interface CreateRentalDealPayload {
  userId: string
  bikeId: string
  startDate: string | null
  days: number
  batteryIds: string[]
  paymentMethod: 'sbp' | 'card'
  parentFullName?: string | null
  parentPhone?: string | null
}

export interface FinishRentalDealPayload {
  actualReturnDate: string
  actualReturnTime: string
  returnCondition: string
  damageDescription: string
}

export interface UpdateRentalNextPaymentPayload {
  linkMethodOnNextPayment: boolean
  paymentMethod: 'sbp' | 'card'
}
