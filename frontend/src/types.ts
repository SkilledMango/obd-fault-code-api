/** Mirrors the API's Severity enum, serialised as a string. */
export type Severity = 'Low' | 'Medium' | 'High' | 'Critical'

export const SEVERITIES: Severity[] = ['Low', 'Medium', 'High', 'Critical']

/** One catalogue entry, exactly as GET /api/fault-codes returns it. */
export interface FaultCode {
  code: string
  system: string
  title: string
  plainExplanation: string
  severity: Severity
  commonCauses: string[]
  driveAdvice: string
  source: string
}

export interface FaultCodeFilters {
  system?: string
  severity?: Severity | ''
  search?: string
}
