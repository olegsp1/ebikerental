export interface Battery {
  id: string
  brand: string
  name: string
  number: string
  type: string
  compatibleModels: string
  dailyPriceKop: number
  valueKop: number
  lossPenaltyKop: number
  isActive: boolean
  createdAt: string
}

export interface SaveBatteryPayload {
  brand: string
  name: string
  number: string
  type: string
  compatibleModels: string
  dailyPriceKop: number
  valueKop: number
  lossPenaltyKop: number
  isActive: boolean
}
