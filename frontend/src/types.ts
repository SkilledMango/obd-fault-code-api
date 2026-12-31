/** Mirrors the API's Severity enum, serialised as a string. */
export type Severity = 'Low' | 'Medium' | 'High' | 'Critical'

export const SEVERITIES: Severity[] = ['Low', 'Medium', 'High', 'Critical']

/** Explanation language. Every entry carries both English and Hebrew text. */
export type Language = 'en' | 'he'

/** One catalogue entry, exactly as GET /api/fault-codes returns it. */
export interface FaultCode {
  code: string
  system: string
  title: string
  titleHe: string
  plainExplanation: string
  plainExplanationHe: string
  severity: Severity
  commonCauses: string[]
  commonCausesHe: string[]
  driveAdvice: string
  driveAdviceHe: string
  source: string
}

export interface FaultCodeFilters {
  system?: string
  severity?: Severity | ''
  search?: string
}
