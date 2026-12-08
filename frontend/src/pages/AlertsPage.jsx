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
      <div className="date-range-controls" aria-label="Filter by date">
        <select
          className="date-range"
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
        {dateRange === 'custom' && (
          <>
            <label className="date-range-field">
              <span>From (UTC)</span>
              <input
                className="date-range-input"
                type="date"
                value={customDateFrom}
                onChange={(event) => {
                  setCustomDateFrom(event.target.value)
                  setError('')
                  setPage(1)
                }}
              />
            </label>
            <label className="date-range-field">
              <span>To (UTC)</span>
              <input
                className="date-range-input"
                type="date"
                value={customDateTo}
                onChange={(event) => {
                  setCustomDateTo(event.target.value)
                  setError('')
                  setPage(1)
                }}
              />
            </label>
          </>
        )}
      </div>
      {dateRangeError && <p className="date-range-error" role="alert">{dateRangeError}</p>}

      <section className="metric-grid" aria-label="Security metrics">
        <article className="metric-card">
          <div className="metric-top"><span>Active alerts</span><span className="metric-icon alert-icon"><Icon name="shield" size={17} /></span></div>
          <div className="metric-value">{totalCount}</div>
          <div className="metric-foot">Alerts matching API filters</div>
        </article>
        <article className="metric-card">
          <div className="metric-top"><span>Mean time to respond</span><span className="metric-icon time-icon"><Icon name="clock" size={17} /></span></div>
          <div className="metric-value">18<span className="metric-unit">m</span> 42<span className="metric-unit">s</span><span className="metric-trend positive"><Icon name="arrow" size={13} /> 8%</span></div>
          <div className="metric-foot">vs. 20m 19s previous period</div>
        </article>
        <article className="metric-card">
          <div className="metric-top"><span>Events analyzed</span><span className="metric-icon events-icon"><Icon name="activity" size={17} /></span></div>
          <div className="metric-value">1.28<span className="metric-unit">M</span><span className="metric-trend positive"><Icon name="arrow" size={13} /> 6.4%</span></div>
          <div className="metric-foot">Across 16 connected data sources</div>
        </article>
        <article className="metric-card">
          <div className="metric-top"><span>Assets protected</span><span className="metric-icon assets-icon"><Icon name="server" size={17} /></span></div>
          <div className="metric-value">2,847 <span className="metric-trend neutral">98.6%</span></div>
          <div className="metric-foot">Coverage across your organization</div>
        </article>
      </section>

      <section className="insights-grid">
        <article className="panel threat-panel">
          <div className="panel-heading">
            <div><h2>Threat activity</h2><p>Events detected over the last 24 hours</p></div>
            <button className="panel-menu" type="button" aria-label="Threat activity options"><Icon name="more" /></button>
          </div>
          <div className="chart-legend"><span><i className="legend-dot detected" /> Detected events</span><span><i className="legend-dot investigated" /> Investigated</span></div>
          <div className="chart-wrap" role="img" aria-label="Threat activity chart, showing detected events and investigations over the last 24 hours">
            <div className="chart-y-labels"><span>400</span><span>300</span><span>200</span><span>100</span><span>0</span></div>
            <svg className="activity-chart" viewBox="0 0 600 150" preserveAspectRatio="none" aria-hidden="true">
              <defs>
                <linearGradient id="chartFill" x1="0" x2="0" y1="0" y2="1">
                  <stop offset="0%" stopColor="#7468f0" stopOpacity=".24" />
                  <stop offset="100%" stopColor="#7468f0" stopOpacity="0" />
                </linearGradient>
              </defs>
              <path className="chart-gridline" d="M0 20H600M0 50H600M0 80H600M0 110H600M0 140H600" />
              <polygon points={`0,140 ${chartPoints} 600,140`} fill="url(#chartFill)" />
              <polyline points={chartPoints} fill="none" stroke="#8478ff" strokeWidth="2.5" vectorEffect="non-scaling-stroke" />
              <polyline points="0,132 40,128 80,133 120,118 160,121 200,108 240,115 280,99 320,110 360,88 400,103 440,92 480,105 520,78 560,91 600,70" fill="none" stroke="#39c6a5" strokeWidth="2" vectorEffect="non-scaling-stroke" />
            </svg>
          </div>
          <div className="chart-x-labels"><span>12 AM</span><span>4 AM</span><span>8 AM</span><span>12 PM</span><span>4 PM</span><span>8 PM</span><span>Now</span></div>
        </article>

        <article className="panel breakdown-panel">
          <div className="panel-heading"><div><h2>Alert breakdown</h2><p>By priority · loaded API results</p></div><button className="panel-menu" type="button" aria-label="Alert breakdown options"><Icon name="more" /></button></div>
          <div className="severity-total"><strong>{alerts.length}</strong><span>Loaded alerts</span></div>
          <div className="severity-bar" aria-label="Alert breakdown by priority">
            {priorities.map((priority) => (
              <span
                className={`bar-${priority.toLowerCase()}`}
                key={priority}
                style={{ width: `${alerts.length ? severityCounts[priority] / alerts.length * 100 : 0}%` }}
              />
            ))}
          </div>
          <div className="severity-list">
            {priorities.map((priority) => (
              <div key={priority}>
                <span><i className={`severity-dot ${priority.toLowerCase()}-dot`} />{priority}</span>
                <strong>{severityCounts[priority]}</strong>
                <small>{alerts.length ? `${(severityCounts[priority] / alerts.length * 100).toFixed(1)}%` : '0%'}</small>
              </div>
            ))}
          </div>
        </article>
      </section>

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
            <span className="visually-hidden">Search alerts by content</span>
            <input
              type="search"
              value={query}
              onChange={(event) => {
                setPage(1)
                onQueryChange(event.target.value)
              }}
              placeholder="Search alerts by title, IP, asset, or customer"
            />
          </label>
          {['All events', ...priorities].map((filter) => (
            <button
              className={`filter-chip${priorityFilter === filter ? ' selected' : ''}`}
              key={filter}
              onClick={() => { setPriorityFilter(filter); setPage(1) }}
              type="button"
              aria-pressed={priorityFilter === filter}
            >
              {filter === 'All events' ? filter : <><i className={`severity-dot ${filter.toLowerCase()}-dot`} />{filter}</>}
            </button>
          ))}
          <span className="filter-divider" aria-hidden="true" />
          {['All statuses', ...statuses].map((filter) => (
            <button
              className={`filter-chip${statusFilter === filter ? ' selected' : ''}`}
              key={filter}
              onClick={() => { setStatusFilter(filter); setPage(1) }}
              type="button"
              aria-pressed={statusFilter === filter}
            >
              {filter}
            </button>
          ))}
          {customers.length > 0 && (
            <div className="customer-filter-options" role="group" aria-label="Filter by customer">
              <button
                className={`filter-chip${customerFilter.length === 0 ? ' selected' : ''}`}
                type="button"
                aria-pressed={customerFilter.length === 0}
                onClick={() => { setCustomerFilter([]); setPage(1) }}
              >
                All customers
              </button>
              {customers.map((customer) => (
                <label className="customer-filter-option" key={customer.id}>
                  <input
                    type="checkbox"
                    checked={customerFilter.includes(customer.id)}
                    onChange={(event) => {
                      setCustomerFilter((current) => event.target.checked
                        ? [...current, customer.id]
                        : current.filter((id) => id !== customer.id))
                      setPage(1)
                    }}
                  />
                  {customer.name}
                </label>
              ))}
            </div>
          )}
          <button
            className="reset-filters"
            disabled={priorityFilter === 'All events' && statusFilter === 'All statuses' && !dateRange && !customDateFrom && !customDateTo && sortOrder === 'newest' && customerFilter.length === 0 && !query.trim()}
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
