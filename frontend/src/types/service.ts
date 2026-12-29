export type ServiceStatus = 'ok' | 'not_configured' | 'emulator' | 'error'

export interface PodpislonServiceInfo {
  status: ServiceStatus
  error: string | null
  companyName: string | null
  inn: string | null
  kpp: string | null
  signingsBalance: string | null
}

export interface SmsRuServiceInfo {
  status: ServiceStatus
  error: string | null
  balanceKop: number | null
}

export interface ServicesOverview {
  podpislon: PodpislonServiceInfo
  smsRu: SmsRuServiceInfo
  checkedAt: string
}
