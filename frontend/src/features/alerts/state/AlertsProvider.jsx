import { useCallback } from 'react'

import AlertsContext from './AlertsContext'
import useAlerts from './useAlerts'
import useSimulationClock from './useSimulationClock'
import useSlaNotifications from './useSlaNotifications'
import useAlertGenerator from '../generator/useAlertGenerator'
import useGeneratorKlanten, { kiesWillekeurigeKlant } from '../generator/useGeneratorKlanten'
import SlaNotificationToasts from '../components/SlaNotificationToasts'

function AlertsProvider({ query, onQueryChange, children }) {
  const simulationClock = useSimulationClock()
  const alertData = useAlerts(query, simulationClock.now)
  const { notifications, dismissNotification } = useSlaNotifications(
    alertData.alerts,
    simulationClock.now,
  )
  // US-05: elke gegenereerde alert krijgt een willekeurige klant uit de klanten van de gebruiker
  const generatorKlanten = useGeneratorKlanten()
  const { addAlert, refreshAlerts, deleteAllAlerts } = alertData
  const addGegenereerdeAlert = useCallback((alert) => {
    const klant = kiesWillekeurigeKlant(generatorKlanten)
    return addAlert(klant ? { ...alert, klantId: klant.id } : alert)
  }, [addAlert, generatorKlanten])
  const generator = useAlertGenerator(alertData.testTemplates, addGegenereerdeAlert)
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
        generatorKlanten,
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
