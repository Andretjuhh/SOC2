import { useCallback, useEffect, useMemo, useState } from 'react'

import { filterAlerts } from '../utils/filterAlerts'
import { getAlertMetrics } from '../utils/getAlertMetrics'
import { startAlertPolling } from './alertPolling'

function foutmelding(response, tekst) {
  if (response.status === 401) return 'Je bent niet ingelogd. Log opnieuw in.'
  if (response.status === 403) return 'Je hebt geen rechten voor deze actie.'
  return `${tekst} (${response.status}).`
}

async function fetchAlerts(url, signal) {
  const requestConfig = { signal }
  const response = await fetch(url, requestConfig)

  const requestWasSuccessful = response.ok

  if (requestWasSuccessful === false) {
    throw new Error(foutmelding(response, 'Alerts laden is mislukt'))
  }

  const data = await response.json()

  return data
}

function mapAlertData(data) {
  const mappedAlerts = data.map((alert) => {
    const hasTitle = alert.title !== null && alert.title !== undefined
    const hasEvent = alert.event !== null && alert.event !== undefined
    const hasOwner = alert.owner !== null && alert.owner !== undefined
    const hasClosedTime = alert.closedTime !== null && alert.closedTime !== undefined

    let alertType = 'Untitled alert'

    if (hasTitle === true) {
      alertType = alert.title
    } else if (hasEvent === true) {
      alertType = alert.event
    }

    let ownerName = 'Unassigned'

    if (hasOwner === true) {
      ownerName = alert.owner
    }

    let closedTimeValue = null

    if (hasClosedTime === true) {
      closedTimeValue = new Date(alert.closedTime).toLocaleString()
    }

    const firstResponseTime = alert.firstResponseTime ?? null
    const applicableSlaDeadline = alert.applicableSlaDeadline
      ?? (firstResponseTime === null ? alert.responseSlaDeadline : alert.resolutionSlaDeadline)

    return {
      id: alert.alertId ?? alert.alertID,
      type: alertType,
      severity: alert.severity,
      status: alert.status ?? (hasClosedTime ? 'Closed' : hasOwner ? 'InProgress' : 'Open'),
      owner: ownerName,
      isClaimed: hasOwner,
      claimedByYou: alert.claimedByYou === true,
      target: alert.affectedAsset,
      sourceIp: alert.sourceIp ?? null,
      observables: alert.observables ?? [],
      time: new Date(alert.detectionTime).toLocaleTimeString(),
      detectionTime: alert.detectionTime,
      closedTime: closedTimeValue,
      firstResponseTime,
      responseSlaDeadline: alert.responseSlaDeadline ?? null,
      resolutionSlaDeadline: alert.resolutionSlaDeadline ?? null,
      applicableSlaDeadline,
      slaStage: firstResponseTime === null ? 'Respond by' : 'Resolve by',
    }
  })

  return mappedAlerts
}

export default function useAlerts(query, now) {
  const [severityFilter, setSeverityFilter] = useState('All events')
  const [alerts, setAlerts] = useState([])
  const [testTemplates, setTestTemplates] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [claimNotice, setClaimNotice] = useState('')
  const [claimingAlertId, setClaimingAlertId] = useState(null)
  const [deletingAlerts, setDeletingAlerts] = useState(false)

  const refreshAlerts = useCallback(async (signal) => {
    try {
      const data = await fetchAlerts('/api/alerts', signal)
      const mappedAlerts = mapAlertData(data)

      setAlerts(mappedAlerts)
      setError('')
      return true
    } catch (requestError) {
      const isNotAbortError = requestError.name !== 'AbortError'

      if (isNotAbortError === true) {
        setError(requestError.message)
      }

      return false
    }
  }, [])

  useEffect(() => {
    const controller = new AbortController()

    async function loadAlerts() {
      try {
        const [templates] = await Promise.all([
          fetchAlerts('/api/alerts/templates', controller.signal),
          refreshAlerts(controller.signal),
        ])

        setTestTemplates(mapAlertData(templates))
      } catch (requestError) {
        const isNotAbortError = requestError.name !== 'AbortError'

        if (isNotAbortError === true) {
          setError(requestError.message)
        }
      } finally {
        const shouldStopLoading = controller.signal.aborted === false

        if (shouldStopLoading === true) {
          setLoading(false)
        }
      }
    }

    loadAlerts()

    return () => {
      controller.abort()
    }
  }, [refreshAlerts])

  useEffect(() => {
    if (loading) {
      return undefined
    }

    return startAlertPolling(refreshAlerts)
  }, [loading, refreshAlerts])

  const filteredEvents = useMemo(
    () => filterAlerts(alerts, query, severityFilter, now),
    [alerts, query, severityFilter, now],
  )

  const metrics = useMemo(() => getAlertMetrics(alerts), [alerts])

  const addAlert = useCallback(async (alert) => {
    try {
      const response = await fetch('/api/alerts', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          event: alert.type,
          severity: alert.severity,
          affectedAsset: alert.target,
          sourceIp: alert.sourceIp ?? null,
          observables: alert.observables ?? [],
          detectionTime: new Date().toISOString(),
        }),
      })

      if (response.ok === false) {
        throw new Error(foutmelding(response, 'Alert aanmaken is mislukt'))
      }

      const createdAlert = await response.json()
      const [mappedAlert] = mapAlertData([createdAlert])

      setAlerts((currentAlerts) => [mappedAlert, ...currentAlerts])
      setError('')
    } catch (requestError) {
      setError(requestError.message)
    }
  }, [])

  const deleteAllAlerts = useCallback(async () => {
    setDeletingAlerts(true)
    setError('')

    try {
      const response = await fetch('/api/alerts', { method: 'DELETE' })
      if (!response.ok) {
        throw new Error(foutmelding(response, 'Alerts verwijderen is mislukt'))
      }

      setAlerts([])
      return true
    } catch (requestError) {
      setError(requestError.message)
      return false
    } finally {
      setDeletingAlerts(false)
    }
  }, [])

  const claimAlert = useCallback(async (alertId) => {
    setClaimNotice('')
    setClaimingAlertId(alertId)

    try {
      const response = await fetch(`/api/alerts/${alertId}/claim`, { method: 'POST' })

      if (response.status === 409) {
        const problem = await response.json()
        await refreshAlerts()
        setClaimNotice(problem.detail ?? 'This alert was just claimed by another user.')
        return
      }

      if (response.ok === false) {
        throw new Error(foutmelding(response, 'Alert claimen is mislukt'))
      }

      const claimedAlert = await response.json()
      const [mappedAlert] = mapAlertData([claimedAlert])

      setAlerts((currentAlerts) => currentAlerts.map((alert) =>
        alert.id === mappedAlert.id ? mappedAlert : alert))
    } catch (requestError) {
      setClaimNotice(requestError.message)
    } finally {
      setClaimingAlertId(null)
    }
  }, [refreshAlerts])

  return {
    alerts,
    testTemplates,
    filteredEvents,
    loading,
    error,
    severityFilter,
    setSeverityFilter,
    metrics,
    deletingAlerts,
    deleteAllAlerts,
    addAlert,
    claimAlert,
    refreshAlerts,
    claimNotice,
    claimingAlertId,
  }
}
