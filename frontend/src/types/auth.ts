export type AuthRole = 'customer' | 'admin'
export type AdminRole = 'admin' | 'manager'

export interface AuthSession {
  accessToken: string
  expiresAt: string
  role: AuthRole
  displayName: string
  adminRole?: AdminRole | null
}

export interface AuthMe {
  id: string
  role: AuthRole
  displayName: string
  phone: string | null
  email: string | null
  login: string | null
  adminRole?: AdminRole | null
}

export interface PhoneCallStartResponse {
  verificationId: string
  callPhone: string
  callPhonePretty: string
  callPhone2: string | null
  callPhone2Pretty: string | null
  expiresAt: string
}

export type PhoneCallStatus = 'pending' | 'authenticated' | 'registration_required' | 'expired'

export interface PhoneCallStatusResponse {
  status: PhoneCallStatus
  session: AuthSession | null
  registrationToken: string | null
}

export interface RegisterPhonePayload {
  registrationToken: string
  lastName: string
  firstName: string
  middleName: string | null
  birthDate: string
  email: string
  privacyPolicyAccepted: boolean
  personalDataConsentAccepted: boolean
}
