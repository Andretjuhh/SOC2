import { useContext, useEffect, useState } from 'react'
import SessionContext from '../features/auth/SessionContext'
import useAlertData from '../features/alerts/state/useAlertData'
import AlertClaimAction from '../features/alerts/ownership/AlertClaimAction'
import CreateTicketDialog from '../features/tickets/CreateTicketDialog'
import { Laadfout } from '../components/StatusMelding'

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
  } = useAlertData()
  const [alerts, setAlerts] = useState([])
  const [alertVoorTicket, setAlertVoorTicket] = useState(null)
  const [totalCount, setTotalCount] = useState(0)
  const [priorityFilter, setPriorityFilter] = useState('All events')
  const [statusFilter, setStatusFilter] = useState('All statuses')
  const [dateRange, setDateRange] = useState('')
  const [sortOrder, setSortOrder] = useState('newest')
  const [customerFilter, setCustomerFilter] = useState([])
  const [customers, setCustomers] = useState([])
  const [ownCustomerId, setOwnCustomerId] = useState('')
  const [page, setPage] = useState(1)
  // Telt op bij "Opnieuw proberen", zodat de alerts opnieuw worden opgehaald
  const [laadPoging, setLaadPoging] = useState(0)
  const [isLoading, setIsLoading] = useState(true)
  const [error, setError] = useState('')

  function handleTicketAangemaakt() {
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
        setError('')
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
  }, [priorityFilter, statusFilter, dateRange, sortOrder, customerFilter, query, page, laadPoging])

  const filteredAlerts = alerts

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
    <section id="activity">
      {/* US-16: grafieken en kerncijfers staan alleen op het dashboard (Overview); hier draait alles om de lijst */}
      <header className="pagina-kop">
        <div>
          <h1>Active alerts <span className="alert-count">{totalCount}</span></h1>
          <p>View alerts from every customer. Tickets can only be created for your customer.</p>
        </div>
      </header>

      <section className="panel alerts-panel" id="alerts">
        {claimNotice && <p className="claim-melding" role="status" aria-live="polite">{claimNotice}</p>}
        <div className="filterbalk" aria-label="Filter and sort alerts">
          <div className="filterrij">
            <label className="filter-zoek">
              <span className="visually-hidden">Search alerts by content</span>
              <input
                type="search"
                value={query}
                onChange={(event) => {
                  setPage(1)
                  onQueryChange(event.target.value)
                }}
                placeholder="Search alerts by content, asset, or customer"
              />
            </label>
            <label className="filter-veld">
              <span>Date</span>
              <select value={dateRange} onChange={(event) => { setDateRange(event.target.value); setPage(1) }}>
                <option value="">All dates</option>
                <option value="1">Today (UTC)</option>
                <option value="2">Last 2 days (UTC)</option>
                <option value="7">Last 7 days (UTC)</option>
                <option value="30">Last 30 days (UTC)</option>
              </select>
            </label>
            <label className="filter-veld">
              <span>Sort</span>
              <select value={sortOrder} onChange={(event) => { setSortOrder(event.target.value); setPage(1) }}>
                <option value="newest">Newest first</option>
                <option value="oldest">Oldest first</option>
              </select>
            </label>
            <button
              className="filter-reset"
              disabled={priorityFilter === 'All events' && statusFilter === 'All statuses' && !dateRange && sortOrder === 'newest' && customerFilter.length === 0 && !query.trim()}
              onClick={resetFilters}
              type="button"
            >
              Reset filters
            </button>
          </div>

          <div className="filterrij">
            <div className="filtergroep" role="group" aria-label="Filter by priority">
              <span className="filtergroep-label">Priority</span>
              <div className="chips">
                {['All events', ...priorities].map((filter) => (
                  <button
                    className={`chip${priorityFilter === filter ? ' chip-aan' : ''}`}
                    key={filter}
                    onClick={() => { setPriorityFilter(filter); setPage(1) }}
                    type="button"
                    aria-pressed={priorityFilter === filter}
                  >
                    {filter === 'All events' ? 'All' : <><i className={`severity-dot ${filter.toLowerCase()}-dot`} />{filter}</>}
                  </button>
                ))}
              </div>
            </div>
            <div className="filtergroep" role="group" aria-label="Filter by status">
              <span className="filtergroep-label">Status</span>
              <div className="chips">
                {['All statuses', ...statuses].map((filter) => (
                  <button
                    className={`chip${statusFilter === filter ? ' chip-aan' : ''}`}
                    key={filter}
                    onClick={() => { setStatusFilter(filter); setPage(1) }}
                    type="button"
                    aria-pressed={statusFilter === filter}
                  >
                    {filter === 'All statuses' ? 'All' : filter}
                  </button>
                ))}
              </div>
            </div>
            {customers.length > 0 && (
              <div className="filtergroep" role="group" aria-label="Filter by customer">
                <span className="filtergroep-label">Customer</span>
                <div className="chips">
                  <button
                    className={`chip${customerFilter.length === 0 ? ' chip-aan' : ''}`}
                    type="button"
                    aria-pressed={customerFilter.length === 0}
                    onClick={() => { setCustomerFilter([]); setPage(1) }}
                  >
                    All
                  </button>
                  {customers.map((customer) => {
                    const gekozen = customerFilter.includes(customer.id)
                    return (
                      <button
                        className={`chip${gekozen ? ' chip-aan' : ''}`}
                        key={customer.id}
                        type="button"
                        aria-pressed={gekozen}
                        onClick={() => {
                          setCustomerFilter((current) => gekozen
                            ? current.filter((id) => id !== customer.id)
                            : [...current, customer.id])
                          setPage(1)
                        }}
                      >
                        {customer.name}
                      </button>
                    )
                  })}
                </div>
              </div>
            )}
          </div>
        </div>
        <div className="table-scroll">
          <table className="alerts-table">
            <thead><tr><th>EVENT</th><th>SOURCE</th><th>PRIORITY</th><th>CUSTOMER</th><th>STATUS</th><th>TIME</th><th>CLAIM</th></tr></thead>
            <tbody>
              {isLoading ? (
                <tr><td className="empty-state" colSpan="8" role="status">Loading alerts…</td></tr>
              ) : error ? (
                <tr><td colSpan="8"><Laadfout compact detail={error} onOpnieuw={() => setLaadPoging((poging) => poging + 1)} /></td></tr>
              ) : filteredAlerts.map((alert) => {
                const priority = enumLabel(alert.priority, priorities)
                const status = enumLabel(alert.status, statuses)
                const claim = claimAlerts.find((item) => String(item.id) === String(alert.id))

                return (
                  <tr key={alert.id}>
                    <td><span className={`event-marker ${priority.toLowerCase()}`} /><strong>{alert.title}</strong></td>
                    <td className="muted-cell">{alert.source}</td>
                    <td><span className={`severity-badge ${priority.toLowerCase()}`}><i className={`severity-dot ${priority.toLowerCase()}-dot`} />{priority}</span></td>
                    <td className="asset-cell">{alert.customerName}</td>
                    <td><span className={`status-badge ${status.toLowerCase()}`}><i />{status}</span></td>
                    <td className="time-cell">{new Date(alert.createdAt).toLocaleString()}</td>
                    <td className="claim-cell">
                      {alert.customerId === ownCustomerId && magClaimen ? (
                        <AlertClaimAction
                          claimedByYou={claim?.claimedByYou}
                          claimedByOther={claim?.isClaimed && !claim?.claimedByYou}
                          owner={claim?.owner}
                          claiming={claimingAlertId === alert.id}
                          onClaim={() => {
                            setAlertVoorTicket({ ...alert, type: alert.title, target: alert.source })
                          }}
                        />
                      ) : (
                        <span className="muted-cell">View only</span>
                      )}
                    </td>
                  </tr>
                )
              })}
              {!isLoading && !error && filteredAlerts.length === 0 && (
                <tr><td className="empty-state" colSpan="8">No alerts match your search and filters.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <div className="table-footer">
          <span>{isLoading ? 'Loading alerts…' : error ? 'Alerts could not be loaded' : `Showing ${firstItem}-${lastItem} of ${totalCount} alerts`}</span>
          <span className="pagination-page">Page {page} of {pageCount}</span>
          <button className="pagination-button" type="button" aria-label="Previous page" disabled={page <= 1 || isLoading} onClick={() => setPage((current) => current - 1)}>‹</button>
          <button className="pagination-button" type="button" aria-label="Next page" disabled={page >= pageCount || isLoading} onClick={() => setPage((current) => current + 1)}>›</button>
        </div>
      </section>

      {alertVoorTicket && (
        <CreateTicketDialog
          key={alertVoorTicket.id}
          alert={alertVoorTicket}
          onClose={() => setAlertVoorTicket(null)}
          onCreated={handleTicketAangemaakt}
        />
      )}

      <footer className="dashboard-footer">
        <span>
          Sentinel SOC <span className="footer-divider">·</span> Demo dashboard
          with sample data
        </span>
        <span>
          Last updated just now <i className="status-dot" />
        </span>
      </footer>
    </section>
  )
}

export default AlertsPage
