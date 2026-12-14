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
  login: string | null
  adminRole?: AdminRole | null
}

export interface PhoneCodeResponse {
  expiresAt: string
  testCode: string | null
}

export interface PhoneVerificationResponse {
  status: 'authenticated' | 'registration_required'
  session: AuthSession | null
  registrationToken: string | null
}

export interface RegisterPhonePayload {
  registrationToken: string
  lastName: string
  firstName: string
  middleName: string | null
  birthDate: string
}
