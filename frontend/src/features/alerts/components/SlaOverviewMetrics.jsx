import { useEffect, useState } from 'react'

import { formatSlaCountdown } from '../utils/formatSlaCountdown'
import {
  getSlaOverviewMetrics,
  SLA_NEAR_DEADLINE_PERCENT,
} from '../utils/getSlaOverviewMetrics'

function SlaMetric({ label, value, detail, isDanger = false, isNear = false }) {
  const stateClass = isDanger ? ' danger' : isNear ? ' near' : ''

  return (
    <article className={`sla-summary-card${stateClass}`}>
      <h2>{label}</h2>
      <strong className="sla-summary-value">{value}</strong>
      <p>{detail}</p>
    </article>
  )
}

function getDeadlineDetail(deadline, stage) {
  if (!deadline) {
    return `No ${stage} deadline available`
  }

  const percent = Math.ceil(Math.abs(deadline.remainingPercent))
  return deadline.remainingPercent <= 0
    ? `Overdue by ${percent}% of the ${stage} SLA window`
    : `${Math.ceil(deadline.remainingPercent)}% of the ${stage} SLA window remaining`
}

function SlaOverviewMetrics({ alerts, loading, error }) {
  const [now, setNow] = useState(Date.now)

  useEffect(() => {
    const timerId = window.setInterval(() => setNow(Date.now()), 15000)
    return () => window.clearInterval(timerId)
  }, [])

  const metrics = getSlaOverviewMetrics(alerts, now)
  const unavailable = loading || error
  const nearestResponse = formatSlaCountdown(metrics.nearestResponseDeadline?.deadline, now)
  const nearestResolution = formatSlaCountdown(metrics.nearestResolutionDeadline?.deadline, now)
  const responseIsOverdue = nearestResponse.state === 'overdue'
  const resolutionIsOverdue = nearestResolution.state === 'overdue'

  return (
    <section className="sla-summary-grid" aria-label="SLA overview">
      <SlaMetric
        label="Overdue responses"
        value={unavailable ? '—' : metrics.overdueResponseCount}
        detail="Alerts that missed their response SLA"
        isDanger={!unavailable && metrics.overdueResponseCount > 0}
      />
      <SlaMetric
        label="Overdue resolutions"
        value={unavailable ? '—' : metrics.overdueResolutionCount}
        detail="Unresolved alerts past their SLA"
        isDanger={!unavailable && metrics.overdueResolutionCount > 0}
      />
      <SlaMetric
        label="Next response deadline"
        value={unavailable ? '—' : nearestResponse.label}
        detail={getDeadlineDetail(metrics.nearestResponseDeadline, 'response')}
        isDanger={!unavailable && responseIsOverdue}
        isNear={!unavailable &&
          !responseIsOverdue &&
          metrics.nearestResponseDeadline?.remainingPercent <= SLA_NEAR_DEADLINE_PERCENT}
      />
      <SlaMetric
        label="Next resolution deadline"
        value={unavailable ? '—' : nearestResolution.label}
        detail={getDeadlineDetail(metrics.nearestResolutionDeadline, 'resolution')}
        isDanger={!unavailable && resolutionIsOverdue}
        isNear={!unavailable &&
          !resolutionIsOverdue &&
          metrics.nearestResolutionDeadline?.remainingPercent <= SLA_NEAR_DEADLINE_PERCENT}
      />
      {error && <p className="sla-summary-error" role="status">{error}</p>}
    </section>
  )
}

export default SlaOverviewMetrics
