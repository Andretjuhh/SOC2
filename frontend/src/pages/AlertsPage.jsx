import { useState } from 'react'

import useAlertData from '../features/alerts/state/useAlertData'
import AlertDateRangeSelector from '../features/alerts/components/AlertDateRangeSelector'
import AlertsDashboardFooter from '../features/alerts/components/AlertsDashboardFooter'
import AlertDetailsDialog from '../features/alerts/components/AlertDetailsDialog'
import AlertsTable from '../features/alerts/components/AlertsTable'
import CreateTicketDialog from '../features/tickets/CreateTicketDialog'

const chartPoints = '0,118 40,108 80,112 120,78 160,88 200,62 240,74 280,44 320,56 360,30 400,48 440,37 480,55 520,23 560,39 600,15'
const priorities = ['Critical', 'High', 'Medium', 'Low']
const statuses = ['New', 'Closed']

function enumLabel(value, labels) {
  if (typeof value === 'number') {
    return labels[value] ?? 'Unknown'
  }

  return typeof value === 'string' ? value : 'Unknown'
}

function getDateBounds(days) {
  const today = new Date()
  const to = today.toISOString().slice(0, 10)
  const from = new Date(Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), today.getUTCDate() - days + 1))

  return { from: from.toISOString().slice(0, 10), to }
}

function AlertsPage({ query, onQueryChange }) {
  const gebruiker = useContext(SessionContext)
  const magClaimen = gebruiker?.rechten?.includes('alerts.claimen')
    && gebruiker?.rechten?.includes('tickets.schrijven')
  const {
    alerts: claimAlerts,
    claimAlert,
    claimNotice,
    claimingAlertId,
    simulationClock,
    onQueryChange,
  } = useAlertData()
  const [alerts, setAlerts] = useState([])
  const [ticketsByAlert, setTicketsByAlert] = useState({})
  const [alertVoorTicket, setAlertVoorTicket] = useState(null)

  function handleTicketAangemaakt(ticket) {
    setTicketsByAlert((current) => ({
      ...current,
      [alertVoorTicket.id]: ticket.ticketNummer ?? null,
    }))
    claimAlert(alertVoorTicket.id)
    setAlertVoorTicket(null)
  }

  useEffect(() => {
    let active = true
    let hasLoaded = false
    let requestController

    async function loadAlerts() {
      requestController?.abort()

      const controller = new AbortController()
      requestController = controller
      const params = new URLSearchParams({ page: String(page), pageSize: '100', sortOrder })
      if (priorityFilter !== 'All events') params.set('priority', priorityFilter)
      if (statusFilter !== 'All statuses') params.set('status', statusFilter)
      if (customerFilter.length > 0) params.set('customerIds', customerFilter.join(','))
      if (query.trim()) params.set('search', query.trim())
      if (dateRange) {
        const bounds = getDateBounds(Number(dateRange))
        params.set('from', bounds.from)
        params.set('to', bounds.to)
      }

      if (!hasLoaded) {
        setIsLoading(true)
        setError('')
      }

      try {
        const response = await fetch(`/api/alerts/filtered?${params}`, { signal: controller.signal })
        let payload

        try {
          payload = await response.json()
        } catch {
          throw new Error(`De API stuurde geen geldig antwoord (HTTP ${response.status}).`)
        }

        if (!response.ok) {
          const validationMessages = Object.values(payload.errors ?? {}).flat().join(' ')
          throw new Error(payload.detail || validationMessages || `Ophalen van alerts is mislukt (HTTP ${response.status}).`)
        }

        if (!Array.isArray(payload.items) || typeof payload.totalCount !== 'number') {
          throw new Error('De API stuurde een onverwacht antwoord voor alerts.')
        }

        if (!active || controller.signal.aborted) return

        setAlerts(payload.items)
        setTotalCount(payload.totalCount)
        setCustomers(Array.isArray(payload.customers) ? payload.customers : [])
        setOwnCustomerId(payload.ownCustomerId ?? '')
        setPage((currentPage) => Math.min(currentPage, Math.max(1, Math.ceil(payload.totalCount / 100))))
        hasLoaded = true
      } catch (requestError) {
        if (requestError.name === 'AbortError') return

        if (!active) return

        const message = requestError instanceof TypeError
          ? 'De API is niet bereikbaar. Controleer of de backend draait en probeer het opnieuw.'
          : requestError instanceof Error
            ? requestError.message
            : 'Er is een onbekende fout opgetreden bij het ophalen van alerts.'
        setError(message)
      } finally {
        if (active && !controller.signal.aborted) setIsLoading(false)
      }
    }

    loadAlerts()
    const pollingId = window.setInterval(loadAlerts, 10_000)

    return () => {
      active = false
      window.clearInterval(pollingId)
      requestController?.abort()
    }
  }, [priorityFilter, statusFilter, dateRange, sortOrder, customerFilter, query, page])

  const filteredAlerts = alerts

  const severityCounts = useMemo(() => {
    return priorities.reduce((counts, priority) => {
      counts[priority] = alerts.filter((alert) => enumLabel(alert.priority, priorities) === priority).length
      return counts
    }, {})
  }, [alerts])

  const resetFilters = () => {
    setPriorityFilter('All events')
    setStatusFilter('All statuses')
    setDateRange('')
    setSortOrder('newest')
    setCustomerFilter([])
    setPage(1)
    onQueryChange('')
  }

  const pageCount = Math.max(1, Math.ceil(totalCount / 100))
  const firstItem = totalCount === 0 ? 0 : (page - 1) * 100 + 1
  const lastItem = Math.min(page * 100, totalCount)

  return (
    <section id="alert">
    <select className="date-range" aria-label="Date range">
        <option value="option1">Last 24 hours</option>
        <option value="option2">Last 48 hours</option>
        <option value="option2">Last 7 days</option>
        <option value="option2">Last 30 days</option>
      </select>

      <section className="panel alerts-panel" id="alerts">
        {claimNotice && <p role="status" aria-live="polite">{claimNotice}</p>}
        <div className="alert-filters" aria-label="Filter alerts by severity">
          {['All events', 'Critical', 'High', 'Medium', 'Low'].map((filter) => (
            <button
              className={`filter-chip${severityFilter === filter ? ' selected' : ''}`}
              key={filter}
              onClick={() => setSeverityFilter(filter)}
              type="button"
              aria-pressed={severityFilter === filter}
            >
              {filter === 'All events' ? filter : <><i className={`severity-dot ${filter.toLowerCase()}-dot`} />{filter}</>}
            </button>
          ))}
        </div>
        <div className="table-scroll">
          <table className="alerts-table">
            <thead><tr><th>EVENT</th><th>SEVERITY</th><th>OWNER</th><th>AFFECTED ASSET</th><th>DETECTED</th><th>CLOSED</th><th>CLAIM</th></tr></thead>
            <tbody>
              {filteredEvents.map((event) => (
                <tr key={event.id}>
                  <td className="event-name-cell"><span className={`event-marker ${event.severity.toLowerCase()}`} /><strong>{event.type}</strong></td>
                  <td><span className={`severity-badge ${event.severity.toLowerCase()}`}><i className={`severity-dot ${event.severity.toLowerCase()}-dot`} />{event.severity}</span></td>
                  <td className="owner-cell">{event.owner}</td>
                  <td className="asset-cell">{event.target}</td>
                  <td className="time-cell">{event.time}</td>
                  <td className="time-cell">{event.closedTime ?? '—'}</td>
                  <td className="claim-cell">
                    <AlertClaimAction
                      claimedByYou={event.claimedByYou}
                      claimedByOther={event.isClaimed && !event.claimedByYou}
                      owner={event.owner}
                      claiming={claimingAlertId === event.id}
                      onClaim={() => claimAlert(event.id)}
                    />
                  </td>
                </tr>
              ))}
              {loading && (
                <tr><td className="empty-state" colSpan="7">Loading alerts…</td></tr>
              )}
              {!loading && error && (
                <tr><td className="empty-state" colSpan="7">{error}</td></tr>
              )}
              {!loading && !error && filteredEvents.length === 0 && (
                <tr><td className="empty-state" colSpan="7">No alerts match your search and filters.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <div className="table-footer"><span>Showing {filteredEvents.length} of {alerts.length} alerts</span><button type="button" className="pagination-button" disabled>‹</button><button type="button" className="pagination-button" disabled>›</button></div>
      </section>

      {alertVoorTicket && (
        <CreateTicketDialog
          key={alertVoorTicket.id}
          alert={alertVoorTicket}
          onClose={() => setAlertVoorTicket(null)}
          onCreated={handleTicketAangemaakt}
        />
      )}

      <footer className="dashboard-footer"><span>Sentinel SOC <span className="footer-divider">·</span> Demo dashboard with sample data</span><span>Last updated just now <i className="status-dot" /></span></footer>
    </section>
  )
}

export default AlertsPage
