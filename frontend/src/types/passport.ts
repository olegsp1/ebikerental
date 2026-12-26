export interface PassportData {
  series: string
  number: string
  issuedBy: string
  issueDate: string
  departmentCode: string
  registrationAddress: string | null
  actualAddress: string | null
}

export interface UserPassportProfile {
  userId: string
  phone: string
  fullName: string
  birthDate: string | null
  email: string | null
  hasPassportData: boolean
  passport: PassportData | null
}

export interface SavePassportDataPayload {
  series: string
  number: string
  issuedBy: string
  issueDate: string
  departmentCode: string
  birthDate: string
  registrationAddress: string
  actualAddress: string
}
