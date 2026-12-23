export type BikeStatus = 'available' | 'rented' | 'service'

export interface BikePhoto {
  id: string
  url: string
  sortOrder: number
  contentType: string
}

export interface Bike {
  id: string
  modelId: string
  modelName: string
  name: string
  inventoryNo: string
  serialNo: string | null
  wheelSizeIn: number | null
  brakes: string | null
  drive: string | null
  maxSpeedKmh: number | null
  battery: string | null
  batteryCells: string | null
  fullChargeHours: number | null
  rangeTwoBatteriesKm: number | null
  weightWithoutBatteryKg: number | null
  weightWithBatteryKg: number | null
  maxLoadKg: number | null
  ingressProtection: string | null
  standType: string | null
  charger: string | null
  chargerValueKop: number
  valueKop: number
  lossPenaltyKop: number
  description: string | null
  countryOfOrigin: string | null
  warrantyInfo: string | null
  serviceLife: string | null
  safetyRules: string | null
  dailyPriceKop: number
  dailyPriceWithoutDiscountKop: number | null
  depositKop: number
  status: BikeStatus
  createdAt: string
  photos: BikePhoto[]
}

export interface CreateBikePayload {
  modelId: string
  name: string
  inventoryNo: string
  serialNo?: string | null
  wheelSizeIn?: number | null
  brakes?: string | null
  drive?: string | null
  maxSpeedKmh?: number | null
  battery?: string | null
  batteryCells?: string | null
  fullChargeHours?: number | null
  rangeTwoBatteriesKm?: number | null
  weightWithoutBatteryKg?: number | null
  weightWithBatteryKg?: number | null
  maxLoadKg?: number | null
  ingressProtection?: string | null
  standType?: string | null
  charger?: string | null
  chargerValueKop?: number
  valueKop?: number
  lossPenaltyKop?: number
  description?: string | null
  countryOfOrigin?: string | null
  warrantyInfo?: string | null
  serviceLife?: string | null
  safetyRules?: string | null
  dailyPriceKop: number
  dailyPriceWithoutDiscountKop?: number | null
  depositKop: number
  status?: BikeStatus
}
