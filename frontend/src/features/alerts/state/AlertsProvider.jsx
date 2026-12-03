import { useCallback } from 'react'

import AlertsContext from './AlertsContext'
import useAlerts from './useAlerts'
import useSimulationClock from './useSimulationClock'
import useAlertGenerator from '../generator/useAlertGenerator'

function AlertsProvider({ query, children }) {
  const simulationClock = useSimulationClock()
  const alertData = useAlerts(query)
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
      }}
    >
      {children}
    </AlertsContext.Provider>
  )
}

export default AlertsProvider
