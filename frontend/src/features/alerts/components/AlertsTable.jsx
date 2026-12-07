import { useEffect, useRef } from 'react'

import AlertClaimAction from '../ownership/AlertClaimAction'
import { formatSlaCountdown } from '../utils/formatSlaCountdown'
import { isAlertSlaOverdue } from '../utils/filterAlerts'
import AlertSeverityFilters from './AlertSeverityFilters'
import SlaTimeRemaining from './SlaTimeRemaining'

function AlertsTable({
  filteredEvents,
  totalAlerts,
  loading,
  error,
  claimNotice,
  severityFilter,
  setSeverityFilter,
  claimAlert,
  claimingAlertId,
  onSelectAlert,
  now,
  highlightAlertId,
}) {
  const highlightedRow = useRef(null)
  const isHighlightedAlertVisible = filteredEvents.some((event) => event.id === highlightAlertId)

  useEffect(() => {
    highlightedRow.current?.scrollIntoView({ behavior: 'smooth', block: 'center' })
  }, [highlightAlertId, isHighlightedAlertVisible])

  return (
    <section className="panel alerts-panel" id="alerts">
      {claimNotice && <p role="status" aria-live="polite">{claimNotice}</p>}

      <AlertSeverityFilters
        selectedSeverity={severityFilter}
        onSeverityChange={setSeverityFilter}
      />

      <div className="table-scroll">
        <table className="alerts-table">
          <thead>
            <tr>
              <th>EVENT</th>
              <th>SEVERITY</th>
              <th>OWNER</th>
              <th>AFFECTED ASSET</th>
              <th>DETECTED</th>
              <th>SLA TIME LEFT</th>
              <th>CLOSED</th>
              <th>CLAIM</th>
            </tr>
          </thead>
          <tbody>
            {filteredEvents.map((event) => (
              <tr
                key={event.id}
                ref={event.id === highlightAlertId ? highlightedRow : null}
                className={[
                  'alert-row',
                  isAlertSlaOverdue(event, now) ? 'sla-overdue' : '',
                  event.id === highlightAlertId ? 'highlighted-alert' : '',
                ].filter(Boolean).join(' ')}
                onClick={() => onSelectAlert(event.id)}
              >
                <td className="event-name-cell">
                  <span className={`event-marker ${event.severity.toLowerCase()}`} />
                  <button
                    className="alert-detail-link"
                    type="button"
                    onClick={(clickEvent) => {
                      clickEvent.stopPropagation()
                      onSelectAlert(event.id)
                    }}
                    aria-label={`Open details for ${event.type}`}
                  >
                    {event.type}
                  </button>
                  {isAlertSlaOverdue(event, now) && (
                    <span className="sla-overdue-badge">SLA overdue</span>
                  )}
                </td>
                <td>
                  <span className={`severity-badge ${event.severity.toLowerCase()}`}>
                    <i className={`severity-dot ${event.severity.toLowerCase()}-dot`} />
                    {event.severity}
                  </span>
                </td>
                <td className="owner-cell">{event.owner}</td>
                <td className="asset-cell">{event.target}</td>
                <td className="time-cell">{event.time}</td>
                <td>
                  <SlaTimeRemaining
                    {...formatSlaCountdown(event.applicableSlaDeadline, now)}
                    stage={event.applicableSlaDeadline ? event.slaStage : null}
                  />
                </td>
                <td className="time-cell">{event.closedTime ?? '—'}</td>
                <td className="claim-cell">
                  <AlertClaimAction
                    claimedByYou={event.claimedByYou}
                    claimedByOther={event.isClaimed && !event.claimedByYou}
                    owner={event.owner}
                    claiming={claimingAlertId === event.id}
                    onClaim={(clickEvent) => {
                      clickEvent.stopPropagation()
                      claimAlert(event.id)
                    }}
                  />
                </td>
              </tr>
            ))}

            {loading && <tr><td className="empty-state" colSpan="8">Loading alerts…</td></tr>}
            {!loading && error && <tr><td className="empty-state" colSpan="8">{error}</td></tr>}
            {!loading && !error && filteredEvents.length === 0 && (
              <tr>
                <td className="empty-state" colSpan="8">
                  No alerts match your search and filters.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>

      <div className="table-footer">
        <span>Showing {filteredEvents.length} of {totalAlerts} alerts</span>
        <button type="button" className="pagination-button" disabled>‹</button>
        <button type="button" className="pagination-button" disabled>›</button>
      </div>
    </section>
  )
}

export default AlertsTable
