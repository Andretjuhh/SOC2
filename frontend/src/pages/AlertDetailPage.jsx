import { startTransition, useCallback, useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import '../styles/ThreatIntel.css'

const retryableStatuses = new Set(['TimedOut', 'RateLimited', 'Failed'])

const verdictLabels = {
  Pending: 'Bezig met controleren',
  Processing: 'Bezig met controleren',
  Malicious: 'Schadelijk',
  Safe: 'Veilig',
  Unknown: 'Onbekend',
  Skipped: 'Overgeslagen',
  TimedOut: 'Time-out',
  RateLimited: 'Aanvraaglimiet bereikt',
  Failed: 'Verrijking mislukt',
}

function display(value) {
  return value === null || value === undefined || value === '' ? 'Niet beschikbaar' : value
}

function AlertDetailPage() {
  const { id } = useParams()
  const [pageState, setPageState] = useState({ id: null, alert: null, error: '' })
  const [isRetrying, setIsRetrying] = useState(false)
  const [notice, setNotice] = useState('')

  const loadAlert = useCallback(async (signal) => {
    const response = await fetch(`/api/alerts/${id}`, { signal })
    if (!response.ok) {
      if (response.status === 404) throw new Error('Deze alert bestaat niet of is niet toegankelijk.')
      throw new Error(`Ophalen van de alert is mislukt (HTTP ${response.status}).`)
    }
    const payload = await response.json()
    startTransition(() => setPageState({ id, alert: payload, error: '' }))
  }, [id])

  useEffect(() => {
    const controller = new AbortController()
    loadAlert(controller.signal)
      .catch((loadError) => {
        if (loadError.name !== 'AbortError')
          startTransition(() => setPageState({ id, alert: null, error: loadError.message }))
      })

    const updates = new EventSource('/api/alerts/updates')
    updates.onmessage = (event) => {
      try {
        if (JSON.parse(event.data).alertId === Number(id))
          loadAlert(controller.signal).catch((loadError) => {
            if (loadError.name !== 'AbortError')
              startTransition(() => setPageState({ id, alert: null, error: loadError.message }))
          })
      } catch {
        startTransition(() => setPageState({ id, alert: null, error: 'De realtime alertupdate bevatte ongeldige gegevens.' }))
      }
    }

    return () => {
      controller.abort()
      updates.close()
    }
  }, [id, loadAlert])

  async function retryEnrichment() {
    setIsRetrying(true)
    setNotice('')
    try {
      const response = await fetch(`/api/alerts/${id}/threat-intelligence/retry`, { method: 'POST' })
      if (response.status === 429) {
        const retryAfter = response.headers.get('Retry-After')
        throw new Error(retryAfter
          ? `De aanvraaglimiet is bereikt. Probeer het over ${retryAfter} seconden opnieuw.`
          : 'De aanvraaglimiet is bereikt. Probeer het later opnieuw.')
      }
      if (!response.ok) {
        const body = await response.json().catch(() => ({}))
        throw new Error(body.message || body.detail || `Opnieuw proberen is mislukt (HTTP ${response.status}).`)
      }
      setNotice('Threat Intel-verrijking opnieuw gestart.')
      await loadAlert()
    } catch (retryError) {
      setNotice(retryError.message)
    } finally {
      setIsRetrying(false)
    }
  }

  const alert = pageState.id === id ? pageState.alert : null
  const error = pageState.id === id ? pageState.error : ''
  if (!alert && !error) return <section className="alert-detail"><p role="status">Alert laden…</p></section>
  if (error && !alert) return <section className="alert-detail"><p role="alert">{error}</p><Link to="/alerts">Terug naar alerts</Link></section>
  if (!alert) return null

  const observables = Array.isArray(alert.threatObservables) ? alert.threatObservables : []
  const hasRetryable = observables.some((item) => retryableStatuses.has(item.status))

  return (
    <section className="alert-detail">
      <Link className="alert-detail-back" to="/alerts">← Terug naar alerts</Link>
      <header className="alert-detail-heading">
        <div>
          <p className="alert-detail-eyebrow">Alert #{alert.alertID}</p>
          <h1>{alert.event}</h1>
          <p>{alert.affectedAsset} · {alert.sourceIp || 'Geen bron-IP'}</p>
        </div>
        <span className={`severity-badge ${(alert.severity || 'Low').toLowerCase()}`}>{alert.severity}</span>
      </header>

      <section className="threat-intel-widget" aria-labelledby="threat-intel-title">
        <div className="threat-intel-heading">
          <div>
            <h2 id="threat-intel-title">Threat Intel</h2>
            <p>Externe reputatie-informatie per observable</p>
          </div>
          {hasRetryable && (
            <button type="button" onClick={retryEnrichment} disabled={isRetrying}>
              {isRetrying ? 'Bezig…' : 'Opnieuw proberen'}
            </button>
          )}
        </div>
        {notice && <p className="threat-intel-notice" role="status">{notice}</p>}
        {error && <p role="alert">{error}</p>}
        {observables.length === 0 ? (
          <p>Geen observables beschikbaar voor controle.</p>
        ) : (
          <div className="threat-observable-list">
            {observables.map((item) => (
              <article className="threat-observable" key={item.id}>
                <div className="threat-observable-title">
                  <strong>{item.value}</strong>
                  <span className={`threat-verdict threat-verdict-${(item.status || 'Unknown').toLowerCase()}`}>
                    {verdictLabels[item.status] || 'Niet beschikbaar'}
                  </span>
                </div>
                <dl>
                  <dt>Type</dt><dd>{display(item.kind)}</dd>
                  <dt>Reputatiescore</dt><dd>{item.reputationScore == null ? 'Niet beschikbaar' : `${item.reputationScore}%`}</dd>
                  <dt>Provider</dt><dd>{display(item.provider)}</dd>
                  <dt>Actoraliassen</dt><dd>{item.actorAliases?.length ? item.actorAliases.join(', ') : 'Niet beschikbaar'}</dd>
                  <dt>Bron</dt>
                  <dd>{item.sourceUrl
                    ? <a href={item.sourceUrl} target="_blank" rel="noreferrer">Bekijk bij {item.provider || 'provider'}</a>
                    : 'Niet beschikbaar'}</dd>
                  <dt>Gecontroleerd</dt><dd>{item.checkedAt ? new Date(item.checkedAt).toLocaleString() : 'Niet beschikbaar'}</dd>
                  {item.errorMessage && <><dt>Details</dt><dd>{item.errorMessage}</dd></>}
                </dl>
              </article>
            ))}
          </div>
        )}
      </section>
    </section>
  )
}

export default AlertDetailPage
