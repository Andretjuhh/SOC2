import { formatSlaCountdown } from './formatSlaCountdown.js'

export function isAlertSlaOverdue(alert, now = Date.now()) {
  return !alert.closedTime
    && formatSlaCountdown(alert.applicableSlaDeadline, now).state === 'overdue'
}

export function filterAlerts(alerts, query, severityFilter, now = Date.now()) {
  const normalizedQuery = query.trim().toLowerCase()

  return alerts
    .filter((alert) => {
      const matchesSeverity = severityFilter === 'All events' || alert.severity === severityFilter
      const observableValues = (alert.observables ?? [])
        .map((observable) => typeof observable === 'string' ? observable : observable.value ?? '')
        .join(' ')
      const matchesQuery = !normalizedQuery
        || `${alert.type} ${alert.target} ${alert.sourceIp ?? ''} ${observableValues} ${alert.severity}`
          .toLowerCase()
          .includes(normalizedQuery)

      return matchesSeverity && matchesQuery
    })
    .sort((left, right) =>
      Number(isAlertSlaOverdue(right, now)) - Number(isAlertSlaOverdue(left, now)))
}
