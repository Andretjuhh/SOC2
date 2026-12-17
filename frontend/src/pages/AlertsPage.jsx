import { useContext, useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import Icon from '../layouts/Icon.jsx'
import SessionContext from '../features/auth/SessionContext'
import useAlertData from '../features/alerts/state/useAlertData'
import AlertClaimAction from '../features/alerts/ownership/AlertClaimAction'
import CreateTicketDialog from '../features/tickets/CreateTicketDialog'
import { Laadfout } from '../components/StatusMelding'

const chartPoints = '0,118 40,108 80,112 120,78 160,88 200,62 240,74 280,44 320,56 360,30 400,48 440,37 480,55 520,23 560,39 600,15'
const priorities = ['Critical', 'High', 'Medium', 'Low']
const statuses = ['New', 'Closed']
const threatIntelLabels = {
  Pending: 'Threat Intel: Checking',
  Malicious: 'Threat Intel: Threat detected',
  TimedOut: 'Threat Intel: Timed out',
  RateLimited: 'Threat Intel: Rate limited',
  Failed: 'Threat Intel: Check failed',
  Skipped: 'Threat Intel: Skipped',
  Complete: 'Threat Intel: Check complete',
  NotChecked: 'Threat Intel: Not checked',
}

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
  const navigate = useNavigate()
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
  const [customDateFrom, setCustomDateFrom] = useState('')
  const [customDateTo, setCustomDateTo] = useState('')
  const [sortOrder, setSortOrder] = useState('newest')
  const [customerFilter, setCustomerFilter] = useState([])
  const [customers, setCustomers] = useState([])
  const [customerSearch, setCustomerSearch] = useState('')
  const [ownCustomerId, setOwnCustomerId] = useState('')
  const [page, setPage] = useState(1)
  // Telt op bij "Opnieuw proberen", zodat de alerts opnieuw worden opgehaald
  const [laadPoging, setLaadPoging] = useState(0)
  const [isLoading, setIsLoading] = useState(true)
  const [error, setError] = useState('')
  const [realtimeConnected, setRealtimeConnected] = useState(true)
  const dateRangeError = dateRange === 'custom'
    && customDateFrom
    && customDateTo
    && customDateFrom > customDateTo
    ? 'The end date cannot be before the start date.'
    : ''
  const allCustomersSelected = customerFilter.length === 0
    || (customers.length > 0 && customers.every((customer) => customerFilter.includes(customer.id)))
  const customerFilterLabel = allCustomersSelected
    ? 'All customers'
    : customerFilter.length === 1
      ? customers.find((customer) => customer.id === customerFilter[0])?.name ?? '1 customer selected'
      : `${customerFilter.length} customers selected`
  const visibleCustomers = customers.filter((customer) =>
    customer.name.toLowerCase().includes(customerSearch.trim().toLowerCase()))
  const hasAppliedFilters = priorityFilter !== 'All events'
    || statusFilter !== 'All statuses'
    || Boolean(dateRange || customDateFrom || customDateTo)
    || sortOrder !== 'newest'
    || (customerFilter.length > 0 && !allCustomersSelected)
    || Boolean(query.trim())

  function handleTicketAangemaakt() {
    claimAlert(alertVoorTicket.id)
    setAlertVoorTicket(null)
  }

  useEffect(() => {
    let active = true
    let hasLoaded = false
    let requestController

    async function loadAlerts() {
      if (dateRangeError) {
        setIsLoading(false)
        return
      }

      requestController?.abort()

      const controller = new AbortController()
      requestController = controller
      const params = new URLSearchParams({ page: String(page), pageSize: '100', sortOrder })
      if (priorityFilter !== 'All events') params.set('priority', priorityFilter)
      if (statusFilter !== 'All statuses') params.set('status', statusFilter)
      if (customerFilter.length > 0) params.set('customerIds', customerFilter.join(','))
      if (query.trim()) params.set('search', query.trim())
      if (dateRange === 'custom') {
        if (customDateFrom) params.set('from', customDateFrom)
        if (customDateTo) params.set('to', customDateTo)
      } else if (dateRange) {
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
    const updates = new EventSource('/api/alerts/updates')
    updates.onopen = () => setRealtimeConnected(true)
    updates.onerror = () => setRealtimeConnected(false)
    updates.onmessage = (event) => {
      try {
        const update = JSON.parse(event.data)
        if (update.alertId) loadAlerts()
      } catch {
        setError('De realtime alertupdate bevatte ongeldige gegevens.')
      }
    }

    return () => {
      active = false
      window.clearInterval(pollingId)
      updates.close()
      requestController?.abort()
    }
  }, [priorityFilter, statusFilter, dateRange, customDateFrom, customDateTo, dateRangeError, sortOrder, customerFilter, query, page, laadPoging])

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
    setCustomDateFrom('')
    setCustomDateTo('')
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
      <section className="panel alerts-panel" id="alerts">
        {!realtimeConnected && (
          <p className="realtime-status" role="status" aria-live="polite">
            Realtime connection lost. Alerts are being refreshed every 10 seconds while it reconnects.
          </p>
        )}
        {claimNotice && <p role="status" aria-live="polite">{claimNotice}</p>}
        <div className="alerts-heading">
          <div><div className="alerts-title"><h2>All alerts</h2><span className="alert-count">{totalCount}</span></div><p>View alerts from every customer. Tickets can only be created for your customer.</p></div>
        </div>
        <div className="alert-filters" aria-label="Filter and sort alerts">
          <label className="alert-search">
            <input
              type="search"
              aria-label="Search alerts by content"
              value={query}
              onChange={(event) => {
                setPage(1)
                onQueryChange(event.target.value)
              }}
              placeholder="Search alerts by title, IP, asset, or customer"
            />
          </label>
          <label className="filter-control">
            <span className="visually-hidden">Priority</span>
            <select
              className="filter-select"
              aria-label="Priority"
              value={priorityFilter}
              onChange={(event) => { setPriorityFilter(event.target.value); setPage(1) }}
            >
              <option value="All events">All priorities</option>
              {priorities.map((priority) => <option key={priority} value={priority}>{priority}</option>)}
            </select>
          </label>
          <label className="filter-control">
            <span className="visually-hidden">Status</span>
            <select
              className="filter-select"
              aria-label="Status"
              value={statusFilter}
              onChange={(event) => { setStatusFilter(event.target.value); setPage(1) }}
            >
              <option value="All statuses">All statuses</option>
              {statuses.map((status) => <option key={status} value={status}>{status}</option>)}
            </select>
          </label>
          {customers.length > 0 && (
            <details className="customer-filter">
              <summary className="filter-select customer-filter-trigger" aria-label="Filter by customer">
                <span>{customerFilterLabel}</span>
                <span className="customer-filter-chevron" aria-hidden="true">⌄</span>
              </summary>
              <div className="customer-filter-menu">
                <label className="customer-filter-search">
                  <input
                    type="search"
                    value={customerSearch}
                    onChange={(event) => setCustomerSearch(event.target.value)}
                    placeholder="Search customers..."
                    aria-label="Search customers"
                  />
                </label>
                <button
                  className="customer-select-all"
                  type="button"
                  aria-pressed={allCustomersSelected}
                  onClick={() => {
                    setCustomerFilter(allCustomersSelected ? [] : customers.map((customer) => customer.id))
                    setPage(1)
                  }}
                >
                  <input type="checkbox" checked={allCustomersSelected} readOnly tabIndex={-1} />
                  Select all
                </button>
                <div className="customer-filter-list">
                  {visibleCustomers.map((customer) => (
                    <label className="customer-filter-option" key={customer.id}>
                      <input
                        type="checkbox"
                        checked={allCustomersSelected || customerFilter.includes(customer.id)}
                        onChange={(event) => {
                          setCustomerFilter((current) => {
                            if (current.length === 0 && !event.target.checked) {
                              return customers
                                .filter((item) => item.id !== customer.id)
                                .map((item) => item.id)
                            }
                            return event.target.checked
                              ? [...current, customer.id]
                              : current.filter((id) => id !== customer.id)
                          })
                          setPage(1)
                        }}
                      />
                      <span>{customer.name}</span>
                    </label>
                  ))}
                  {visibleCustomers.length === 0 && <span className="customer-filter-empty">No customers found</span>}
                </div>
              </div>
            </details>
          )}
          <label className="filter-control">
            <span className="visually-hidden">Date range</span>
            <select
              className="filter-select"
              aria-label="Date range"
              value={dateRange}
              onChange={(event) => {
                const nextRange = event.target.value
                setDateRange(nextRange)
                setError('')
                if (nextRange !== 'custom') {
                  setCustomDateFrom('')
                  setCustomDateTo('')
                }
                setPage(1)
              }}
            >
              <option value="">All dates</option>
              <option value="1">Today (UTC)</option>
              <option value="2">Last 2 days (UTC)</option>
              <option value="7">Last 7 days (UTC)</option>
              <option value="30">Last 30 days (UTC)</option>
              <option value="custom">Custom range</option>
            </select>
          </label>
          {dateRange === 'custom' && (
            <div className="custom-date-filter">
              <label>
                <span className="visually-hidden">From (UTC)</span>
                <input
                  className="filter-select custom-date-input"
                  type="date"
                  aria-label="From date"
                  value={customDateFrom}
                  onChange={(event) => {
                    setCustomDateFrom(event.target.value)
                    setError('')
                    setPage(1)
                  }}
                />
              </label>
              <label>
                <span className="visually-hidden">To (UTC)</span>
                <input
                  className="filter-select custom-date-input"
                  type="date"
                  aria-label="To date"
                  value={customDateTo}
                  onChange={(event) => {
                    setCustomDateTo(event.target.value)
                    setError('')
                    setPage(1)
                  }}
                />
              </label>
            </div>
          )}
          <label className="filter-control">
            <span className="visually-hidden">Sort alerts</span>
            <select
              className="filter-select"
              aria-label="Sort alerts"
              value={sortOrder}
              onChange={(event) => { setSortOrder(event.target.value); setPage(1) }}
            >
              <option value="newest">Newest first</option>
              <option value="oldest">Oldest first</option>
              <option value="priority">Highest priority</option>
            </select>
          </label>
          {dateRangeError && <p className="date-range-error" role="alert">{dateRangeError}</p>}
          <button
            className="reset-filters"
            disabled={!hasAppliedFilters}
            onClick={resetFilters}
            type="button"
          >
            Reset filters
          </button>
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
                const threatIntelStatus = alert.hasThreatIntel
                  ? alert.threatIntelStatus
                  : alert.sourceIp ? 'NotChecked' : null

                return (
                  <tr key={alert.id}>
                    <td>
                      <span className={`event-marker ${priority.toLowerCase()}`} />
                      <button
                        className="alert-detail-link"
                        type="button"
                        onClick={() => navigate(`/alerts/${alert.id}`)}
                      >
                        {alert.title}
                      </button>
                      {threatIntelStatus && (
                        <span
                          className={`threat-intel-indicator status-${threatIntelStatus.toLowerCase()}`}
                          title="Open alert for Threat Intel details"
                        >
                          <Icon name="shield" size={14} />
                          {threatIntelLabels[threatIntelStatus] || 'Threat Intel: Status unavailable'}
                        </span>
                      )}
                    </td>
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
