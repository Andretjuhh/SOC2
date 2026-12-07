export const SLA_NEAR_DEADLINE_PERCENT = 20
const ALERT_PRIORITY_ORDER = {
  Critical: 0,
  High: 1,
  Medium: 2,
  Low: 3,
}

function parseDeadline(value) {
  if (value === null || value === undefined || value === '') {
    return null
  }

  const timestamp = Date.parse(value)
  return Number.isNaN(timestamp) ? null : timestamp
}

function findNearestDeadline(alerts, stage, now) {
  const deadlines = alerts
    .filter((alert) => !alert.closedTime)
    .filter((alert) => stage !== 'response' || !alert.firstResponseTime)
    .filter((alert) => stage !== 'resolution' || !alert.closedTime)
    .map((alert) => {
      const deadline = stage === 'response'
        ? alert.responseSlaDeadline
        : alert.resolutionSlaDeadline
      const timestamp = parseDeadline(deadline)
      const detectedAt = parseDeadline(alert.detectionTime)

      if (timestamp === null || detectedAt === null || timestamp <= detectedAt) {
        return null
      }

      return {
        deadline,
        timestamp,
        remainingPercent: ((timestamp - now) / (timestamp - detectedAt)) * 100,
      }
    })
    .filter((item) => item !== null)

  if (deadlines.length === 0) {
    return null
  }

  deadlines.sort((left, right) =>
    Math.abs(left.timestamp - now) - Math.abs(right.timestamp - now))

  return deadlines[0]
}

export function getHighestPriorityAlertId(alerts, stage) {
  const candidates = alerts
    .filter((alert) => !alert.closedTime)
    .filter((alert) => stage !== 'response' || !alert.firstResponseTime)
    .map((alert) => {
      const deadline = stage === 'response'
        ? alert.responseSlaDeadline
        : alert.resolutionSlaDeadline
      const timestamp = parseDeadline(deadline)
      const detectedAt = parseDeadline(alert.detectionTime)

      if (timestamp === null || detectedAt === null || timestamp <= detectedAt) {
        return null
      }

      return {
        alert,
        timestamp,
      }
    })
    .filter((candidate) => candidate !== null)

  candidates.sort((left, right) =>
    (ALERT_PRIORITY_ORDER[left.alert.severity] ?? Number.MAX_SAFE_INTEGER)
      - (ALERT_PRIORITY_ORDER[right.alert.severity] ?? Number.MAX_SAFE_INTEGER)
    || left.timestamp - right.timestamp)

  return candidates[0]?.alert.id ?? null
}

export function getSlaOverviewMetrics(alerts, now = Date.now()) {
  const overdueResponseCount = alerts.filter((alert) => {
    const deadline = parseDeadline(alert.responseSlaDeadline)
    return !alert.closedTime && !alert.firstResponseTime && deadline !== null && deadline <= now
  }).length

  const overdueResolutionCount = alerts.filter((alert) => {
    const deadline = parseDeadline(alert.resolutionSlaDeadline)
    return !alert.closedTime && deadline !== null && deadline <= now
  }).length

  return {
    overdueResponseCount,
    overdueResolutionCount,
    nearestResponseDeadline: findNearestDeadline(alerts, 'response', now),
    nearestResolutionDeadline: findNearestDeadline(alerts, 'resolution', now),
  }
}
