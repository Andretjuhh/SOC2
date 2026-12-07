import { Link } from 'react-router-dom'

import { formatSlaCountdown } from '../utils/formatSlaCountdown'
import {
  getHighestPriorityAlertId,
  getSlaOverviewMetrics,
  SLA_NEAR_DEADLINE_PERCENT,
} from '../utils/getSlaOverviewMetrics'

function SlaMetric({
  label,
  value,
  detail,
  isDanger = false,
  isNear = false,
  highlightAlertId = null,
}) {
  const stateClass = isDanger ? ' danger' : isNear ? ' near' : ''

  return (
    <Link
      className={`sla-summary-card${stateClass}`}
      to="/alerts"
      state={{ resetAlertFilters: true, highlightAlertId }}
    >
      <h2>{label}</h2>
      <strong className="sla-summary-value">{value}</strong>
      <p>{detail}</p>
    </Link>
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

function SlaOverviewMetrics({ alerts, loading, error, now }) {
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
        highlightAlertId={getHighestPriorityAlertId(alerts, 'response')}
      />
      <SlaMetric
        label="Next resolution deadline"
        value={unavailable ? '—' : nearestResolution.label}
        detail={getDeadlineDetail(metrics.nearestResolutionDeadline, 'resolution')}
        isDanger={!unavailable && resolutionIsOverdue}
        isNear={!unavailable &&
          !resolutionIsOverdue &&
          metrics.nearestResolutionDeadline?.remainingPercent <= SLA_NEAR_DEADLINE_PERCENT}
        highlightAlertId={getHighestPriorityAlertId(alerts, 'resolution')}
      />
      {error && <p className="sla-summary-error" role="status">{error}</p>}
    </section>
  )
}

export default SlaOverviewMetrics
