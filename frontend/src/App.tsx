import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, fetchFaultCodes, fetchSystems, lookupFaultCode } from './api'
import { FaultCodeDetail } from './components/FaultCodeDetail'
import { SeverityBadge } from './components/SeverityBadge'
import { SEVERITIES } from './types'
import type { FaultCode, Language, Severity } from './types'

const API_DOWN_MESSAGE =
  'Could not reach the API. Start it with `dotnet run --project backend/ObdFaultCode.Api`, then reload this page.'

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 0) return API_DOWN_MESSAGE
    if (error.detail) return error.detail
  }
  return 'Something went wrong while talking to the API.'
}

export default function App() {
  // Explanation language; every catalogue entry is bilingual. A shared
  // ?lang=he link opens in Hebrew.
  const [language, setLanguage] = useState<Language>(() =>
    new URLSearchParams(window.location.search).get('lang') === 'he' ? 'he' : 'en',
  )
  const [systems, setSystems] = useState<string[]>([])
  const [system, setSystem] = useState('')
  const [severity, setSeverity] = useState<Severity | ''>('')
  const [searchInput, setSearchInput] = useState('')
  const [search, setSearch] = useState('')

  const [results, setResults] = useState<FaultCode[]>([])
  const [listState, setListState] = useState<'loading' | 'ready' | 'error'>('loading')
  const [listError, setListError] = useState<string | null>(null)

  const [lookupInput, setLookupInput] = useState('')
  const [selected, setSelected] = useState<FaultCode | null>(null)
  const [lookupError, setLookupError] = useState<string | null>(null)
  const [lookingUp, setLookingUp] = useState(false)
  const detailRef = useRef<HTMLDivElement>(null)

  // Debounce the free-text search so typing does not fire a request per key.
  useEffect(() => {
    const timer = setTimeout(() => setSearch(searchInput), 300)
    return () => clearTimeout(timer)
  }, [searchInput])

  useEffect(() => {
    const controller = new AbortController()
    fetchSystems(controller.signal)
      .then(setSystems)
      .catch(() => {
        // The list request below reports API problems; a missing systems
        // list only means the filter dropdown stays empty.
      })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    setListState('loading')
    fetchFaultCodes({ system, severity, search }, controller.signal)
      .then((entries) => {
        setResults(entries)
        setListError(null)
        setListState('ready')
      })
      .catch((error: unknown) => {
        if (error instanceof DOMException && error.name === 'AbortError') return
        setListError(errorMessage(error))
        setListState('error')
      })
    return () => controller.abort()
  }, [system, severity, search])

  function chooseLanguage(next: Language) {
    setLanguage(next)
    const url = new URL(window.location.href)
    if (next === 'he') url.searchParams.set('lang', 'he')
    else url.searchParams.delete('lang')
    window.history.replaceState(null, '', url)
  }

  function showEntry(entry: FaultCode) {
    setSelected(entry)
    setLookupError(null)
    // Keep the URL shareable: ?code=P0300 reopens the same explanation.
    const url = new URL(window.location.href)
    url.searchParams.set('code', entry.code)
    window.history.replaceState(null, '', url)
    detailRef.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' })
  }

  async function runLookup(code: string) {
    setLookingUp(true)
    try {
      showEntry(await lookupFaultCode(code))
    } catch (error) {
      setSelected(null)
      setLookupError(errorMessage(error))
    } finally {
      setLookingUp(false)
    }
  }

  // Honour a shared ?code= link on first load.
  useEffect(() => {
    const code = new URLSearchParams(window.location.search).get('code')
    if (code) {
      setLookupInput(code)
      void runLookup(code)
    }
    // Runs once on mount.
  }, [])

  function onLookupSubmit(event: FormEvent) {
    event.preventDefault()
    if (lookupInput.trim()) void runLookup(lookupInput)
  }

  return (
    <main className="page">
      <header className="page-header">
        <h1>OBD Fault-Code Lookup</h1>
        <p>
          Generic OBD-II diagnostic trouble codes explained in plain language — what the code
          means, how urgent it is, the common causes, and whether it is sensible to keep driving.
          Manufacturer-specific codes are not guessed at. Every explanation is available in
          English and Hebrew.
        </p>
        <div className="language-toggle" role="group" aria-label="Explanation language">
          <button
            type="button"
            aria-pressed={language === 'en'}
            className={language === 'en' ? 'active' : undefined}
            onClick={() => chooseLanguage('en')}
          >
            English
          </button>
          <button
            type="button"
            aria-pressed={language === 'he'}
            className={language === 'he' ? 'active' : undefined}
            onClick={() => chooseLanguage('he')}
            lang="he"
          >
            עברית
          </button>
        </div>
      </header>

      <form className="lookup" onSubmit={onLookupSubmit}>
        <label htmlFor="code-input">Fault code from your scanner</label>
        <div className="lookup-row">
          <input
            id="code-input"
            value={lookupInput}
            onChange={(event) => setLookupInput(event.target.value)}
            placeholder="e.g. P0300"
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
          />
          <button type="submit" disabled={lookingUp || !lookupInput.trim()}>
            {lookingUp ? 'Looking up…' : 'Look up'}
          </button>
        </div>
      </form>

      {lookupError && (
        <p className="notice notice-error" role="alert">
          {lookupError}
        </p>
      )}

      <div ref={detailRef}>{selected && <FaultCodeDetail entry={selected} language={language} />}</div>

      <section aria-label="Browse the catalogue">
        <h2 className="browse-heading">Browse the catalogue</h2>
        <div className="filters">
          <div className="filter">
            <label htmlFor="search-input">Search</label>
            <input
              id="search-input"
              value={searchInput}
              onChange={(event) => setSearchInput(event.target.value)}
              placeholder="Code, title or keyword (English or Hebrew)…"
              autoComplete="off"
            />
          </div>
          <div className="filter">
            <label htmlFor="system-select">System</label>
            <select
              id="system-select"
              value={system}
              onChange={(event) => setSystem(event.target.value)}
            >
              <option value="">All systems</option>
              {systems.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </div>
          <div className="filter">
            <label htmlFor="severity-select">Severity</label>
            <select
              id="severity-select"
              value={severity}
              onChange={(event) => setSeverity(event.target.value as Severity | '')}
            >
              <option value="">All severities</option>
              {SEVERITIES.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </select>
          </div>
        </div>

        {listState === 'loading' && <p className="notice">Loading codes…</p>}
        {listState === 'error' && (
          <p className="notice notice-error" role="alert">
            {listError}
          </p>
        )}
        {listState === 'ready' && results.length === 0 && (
          <p className="notice">No codes match those filters. Try clearing the search.</p>
        )}
        {listState === 'ready' && results.length > 0 && (
          <>
            <p className="result-count" aria-live="polite">
              {results.length} {results.length === 1 ? 'code' : 'codes'}
            </p>
            <ul className="results">
              {results.map((entry) => (
                <li key={entry.code}>
                  <button
                    type="button"
                    className={`result-card${selected?.code === entry.code ? ' selected' : ''}`}
                    onClick={() => showEntry(entry)}
                    aria-current={selected?.code === entry.code || undefined}
                  >
                    <span className="result-top">
                      <span className="result-code">{entry.code}</span>
                      <SeverityBadge severity={entry.severity} />
                    </span>
                    <span
                      className="result-title"
                      dir={language === 'he' ? 'rtl' : undefined}
                      lang={language}
                    >
                      {language === 'he' ? entry.titleHe : entry.title}
                    </span>
                    <span className="result-system">{entry.system}</span>
                  </button>
                </li>
              ))}
            </ul>
          </>
        )}
      </section>

      <footer className="page-footer">
        <p>
          Plain-language guidance, not a substitute for the manufacturer's service manual. Every
          entry names its definition source.
        </p>
      </footer>
    </main>
  )
}
