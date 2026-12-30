import type { FaultCode, FaultCodeFilters } from './types'

/**
 * A failed API call. `detail` carries the API's problem-detail message when
 * it sent one (e.g. why a code is not in the catalogue); `status` is 0 when
 * the API could not be reached at all.
 */
export class ApiError extends Error {
  readonly status: number
  readonly detail: string | null

  constructor(status: number, detail: string | null) {
    super(detail ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.detail = detail
  }
}

async function request<T>(path: string, signal?: AbortSignal): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, { signal, headers: { Accept: 'application/json' } })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, null)
  }

  if (!response.ok) {
    // The API returns RFC 9457 problem details; surface its plain-language
    // detail instead of a bare status code when present.
    let detail: string | null = null
    try {
      const problem = (await response.json()) as { detail?: unknown }
      if (typeof problem.detail === 'string') detail = problem.detail
    } catch {
      // Non-JSON error body — the status alone will have to do.
    }
    throw new ApiError(response.status, detail)
  }

  return (await response.json()) as T
}

/** Builds the list URL, omitting empty filters so the API sees clean params. */
export function faultCodesPath(filters: FaultCodeFilters): string {
  const params = new URLSearchParams()
  if (filters.system) params.set('system', filters.system)
  if (filters.severity) params.set('severity', filters.severity)
  const search = filters.search?.trim()
  if (search) params.set('search', search)
  const query = params.toString()
  return query ? `/api/fault-codes?${query}` : '/api/fault-codes'
}

export function fetchFaultCodes(
  filters: FaultCodeFilters,
  signal?: AbortSignal,
): Promise<FaultCode[]> {
  return request<FaultCode[]>(faultCodesPath(filters), signal)
}

export function fetchSystems(signal?: AbortSignal): Promise<string[]> {
  return request<string[]>('/api/fault-codes/systems', signal)
}

/**
 * Looks up one code. The API normalises case and surrounding whitespace, so
 * the raw input is sent as typed (URL-encoded); unknown or
 * manufacturer-specific codes reject with an ApiError carrying the API's
 * explanation.
 */
export function lookupFaultCode(code: string, signal?: AbortSignal): Promise<FaultCode> {
  return request<FaultCode>(`/api/fault-codes/${encodeURIComponent(code.trim())}`, signal)
}
