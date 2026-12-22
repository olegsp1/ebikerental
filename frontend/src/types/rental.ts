export type RentalDealStatus = 'active' | 'completed' | 'cancelled' | string

export type RentalPaymentStatus =
  | 'pending'
  | 'succeeded'
  | 'failed'
  | 'missing'
  | string

export type RentalDocumentStatus =
  | 'draft'
  | 'pending'
  | 'signed'
  | 'expired'
  | 'cancelled'
  | string

export interface RentalBattery {
  batteryId: string
  brand: string
  model: string
  compatibleModels: string
  dailyPriceKop: number
  valueKop: number
  lossPenaltyKop: number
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
  days: number
  dailyPriceKop: number
  amountKop: number
  depositKop: number
  createdAt: string
  status: RentalDealStatus
  paymentId: string
  paymentStatus: RentalPaymentStatus
  paymentUrl: string | null
  qrCodeDataUrl: string | null
  documentId: string
  documentStatus: RentalDocumentStatus
  documentSigned: boolean
  batteries: RentalBattery[]
  batteriesDailyPriceKop: number
}

export interface CreateRentalDealPayload {
  userId: string
  bikeId: string
  startDate: string | null
  days: number
  batteryIds: string[]
}
