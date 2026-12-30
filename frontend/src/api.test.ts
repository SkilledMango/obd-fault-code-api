import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, faultCodesPath, fetchFaultCodes, lookupFaultCode } from './api'

afterEach(() => {
  vi.unstubAllGlobals()
})

function stubFetch(response: Response) {
  const fetchMock = vi.fn().mockResolvedValue(response)
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

describe('faultCodesPath', () => {
  it('omits empty filters', () => {
    expect(faultCodesPath({})).toBe('/api/fault-codes')
    expect(faultCodesPath({ system: '', severity: '', search: '  ' })).toBe('/api/fault-codes')
  })

  it('includes set filters and trims the search text', () => {
    expect(faultCodesPath({ system: 'Powertrain', severity: 'High', search: ' misfire ' })).toBe(
      '/api/fault-codes?system=Powertrain&severity=High&search=misfire',
    )
  })
})

describe('fetchFaultCodes', () => {
  it('returns the parsed catalogue', async () => {
    const fetchMock = stubFetch(
      new Response(JSON.stringify([{ code: 'P0300' }]), { status: 200 }),
    )
    await expect(fetchFaultCodes({ severity: 'High' })).resolves.toEqual([{ code: 'P0300' }])
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/fault-codes?severity=High',
      expect.objectContaining({ headers: { Accept: 'application/json' } }),
    )
  })
})

describe('lookupFaultCode', () => {
  it('URL-encodes the typed code', async () => {
    const fetchMock = stubFetch(new Response(JSON.stringify({ code: 'P0300' }), { status: 200 }))
    await lookupFaultCode(' p0300 ')
    expect(fetchMock.mock.calls[0][0]).toBe('/api/fault-codes/p0300')
  })

  it('surfaces the API problem detail for unknown codes', async () => {
    stubFetch(
      new Response(
        JSON.stringify({
          title: 'Fault code not found',
          detail: "'P1234' is not a generic OBD-II code in this catalogue.",
          status: 404,
        }),
        { status: 404, headers: { 'Content-Type': 'application/problem+json' } },
      ),
    )
    const error = await lookupFaultCode('P1234').catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(404)
    expect((error as ApiError).detail).toContain('not a generic OBD-II code')
  })

  it('reports an unreachable API as status 0', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
    const error = await lookupFaultCode('P0300').catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(0)
  })
})
