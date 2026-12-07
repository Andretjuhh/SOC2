import { useCallback } from 'react'

import AlertsContext from './AlertsContext'
import useAlerts from './useAlerts'
import useSimulationClock from './useSimulationClock'
import useSlaNotifications from './useSlaNotifications'
import useAlertGenerator from '../generator/useAlertGenerator'
import SlaNotificationToasts from '../components/SlaNotificationToasts'

function AlertsProvider({ query, onQueryChange, children }) {
  const simulationClock = useSimulationClock()
  const alertData = useAlerts(query, simulationClock.now)
  const { notifications, dismissNotification } = useSlaNotifications(
    alertData.alerts,
    simulationClock.now,
  )
  const generator = useAlertGenerator(alertData.testTemplates, alertData.addAlert)
  const { refreshAlerts, deleteAllAlerts } = alertData
  const { pause } = generator
  const resetAlertList = useCallback(() => {
    pause()
    refreshAlerts()
  }, [pause, refreshAlerts])
  const removeAllAlerts = useCallback(async () => {
    pause()
    return deleteAllAlerts()
  }, [deleteAllAlerts, pause])

  return (
    <AlertsContext.Provider
      value={{
        ...alertData,
        generator,
        resetAlertList,
        deleteAllAlerts: removeAllAlerts,
        simulationClock,
        onQueryChange,
      }}
    >
      <>
        {children}
        <SlaNotificationToasts
          notifications={notifications}
          onDismiss={dismissNotification}
        />
      </>
    </AlertsContext.Provider>
  )
}

export default AlertsProvider
