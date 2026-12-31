import type { FaultCode, Language } from '../types'
import { SeverityBadge } from './SeverityBadge'

const LABELS = {
  en: { causes: 'Common causes', drive: 'Can I keep driving?', source: 'Definition source' },
  he: { causes: 'סיבות נפוצות', drive: 'אפשר להמשיך לנהוג?', source: 'מקור ההגדרה' },
} as const

/**
 * Full plain-language explanation for one code, in English or Hebrew.
 * Hebrew renders right-to-left; the code/severity/system header stays LTR
 * because those are identifiers, not prose.
 */
export function FaultCodeDetail({ entry, language }: { entry: FaultCode; language: Language }) {
  const hebrew = language === 'he'
  const labels = LABELS[language]
  const title = hebrew ? entry.titleHe : entry.title
  const explanation = hebrew ? entry.plainExplanationHe : entry.plainExplanation
  const causes = hebrew ? entry.commonCausesHe : entry.commonCauses
  const driveAdvice = hebrew ? entry.driveAdviceHe : entry.driveAdvice

  return (
    <article className="detail" aria-label={`Details for ${entry.code}`}>
      <header className="detail-header">
        <span className="detail-code">{entry.code}</span>
        <SeverityBadge severity={entry.severity} />
        <span className="detail-system">{entry.system}</span>
      </header>
      <div dir={hebrew ? 'rtl' : 'ltr'} lang={language}>
        <h2>{title}</h2>
        <p>{explanation}</p>

        <h3>{labels.causes}</h3>
        <ul>
          {causes.map((cause) => (
            <li key={cause}>{cause}</li>
          ))}
        </ul>

        <h3>{labels.drive}</h3>
        <p className="drive-advice">{driveAdvice}</p>

        <p className="source">
          {labels.source}: {entry.source}
        </p>
      </div>
    </article>
  )
}
