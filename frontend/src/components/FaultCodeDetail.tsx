import type { FaultCode } from '../types'
import { SeverityBadge } from './SeverityBadge'

/** Full plain-language explanation for one code. */
export function FaultCodeDetail({ entry }: { entry: FaultCode }) {
  return (
    <article className="detail" aria-label={`Details for ${entry.code}`}>
      <header className="detail-header">
        <span className="detail-code">{entry.code}</span>
        <SeverityBadge severity={entry.severity} />
        <span className="detail-system">{entry.system}</span>
      </header>
      <h2>{entry.title}</h2>
      <p>{entry.plainExplanation}</p>

      <h3>Common causes</h3>
      <ul>
        {entry.commonCauses.map((cause) => (
          <li key={cause}>{cause}</li>
        ))}
      </ul>

      <h3>Can I keep driving?</h3>
      <p className="drive-advice">{entry.driveAdvice}</p>

      <p className="source">Definition source: {entry.source}</p>
    </article>
  )
}
