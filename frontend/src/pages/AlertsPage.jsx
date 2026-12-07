import { useEffect, useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'

import useAlertData from '../features/alerts/state/useAlertData'
import AlertDateRangeSelector from '../features/alerts/components/AlertDateRangeSelector'
import AlertsDashboardFooter from '../features/alerts/components/AlertsDashboardFooter'
import AlertDetailsDialog from '../features/alerts/components/AlertDetailsDialog'
import AlertsTable from '../features/alerts/components/AlertsTable'
import CreateTicketDialog from '../features/tickets/CreateTicketDialog'

function AlertsPage() {
  const {
    filteredEvents,
    alerts,
    loading,
    error,
    severityFilter,
    setSeverityFilter,
    claimAlert,
    claimNotice,
    claimingAlertId,
    simulationClock,
    onQueryChange,
  } = useAlertData()
  const [alertVoorTicket, setAlertVoorTicket] = useState(null)
  const [selectedAlertId, setSelectedAlertId] = useState(null)
  const location = useLocation()
  const navigate = useNavigate()
  const highlightAlertId = location.state?.highlightAlertId ?? null

  useEffect(() => {
    const navigationState = location.state
    if (!navigationState) {
      return undefined
    }

    if (navigationState.resetAlertFilters) {
      setSeverityFilter('All events')
      if (typeof onQueryChange === 'function') {
        onQueryChange('')
      }
    }

    const timeoutId = window.setTimeout(
      () => navigate(location.pathname, { replace: true, state: null }),
      2000,
    )

    return () => window.clearTimeout(timeoutId)
  }, [location.key, location.pathname, location.state, navigate, onQueryChange, setSeverityFilter])

  function handleTicketAangemaakt(ticket) {
    claimAlert(alertVoorTicket.id, ticket)
    setAlertVoorTicket(null)
  }

  return (
    <section id="alert">
      <AlertDateRangeSelector />

      <AlertsTable
        filteredEvents={filteredEvents}
        totalAlerts={alerts.length}
        loading={loading}
        error={error}
        claimNotice={claimNotice}
        severityFilter={severityFilter}
        setSeverityFilter={setSeverityFilter}
        claimAlert={claimAlert}
        claimingAlertId={claimingAlertId}
        onSelectAlert={setSelectedAlertId}
        now={simulationClock.now}
        highlightAlertId={highlightAlertId}
      />

      {selectedAlertId !== null && (
        <AlertDetailsDialog
          alertId={selectedAlertId}
          onClose={() => setSelectedAlertId(null)}
        />
      )}

      {alertVoorTicket && (
        <CreateTicketDialog
          key={alertVoorTicket.id}
          alert={alertVoorTicket}
          onClose={() => setAlertVoorTicket(null)}
          onCreated={handleTicketAangemaakt}
        />
      )}

      <AlertsDashboardFooter />
    </section>
  )
}

export default AlertsPage