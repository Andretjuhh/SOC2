import { useState } from 'react'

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
  } = useAlertData()
  const [alertVoorTicket, setAlertVoorTicket] = useState(null)
  const [selectedAlertId, setSelectedAlertId] = useState(null)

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