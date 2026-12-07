import { useEffect, useRef, useState } from 'react'

function formatValue(value) {
  if (value === null || value === undefined || value === '') {
    return '—'
  }

  if (typeof value === 'string' && !Number.isNaN(Date.parse(value)) && value.includes('T')) {
    return new Date(value).toLocaleString()
  }

  return String(value)
}

function Detail({ label, value }) {
  const [copyMessage, setCopyMessage] = useState('')
  const displayValue = formatValue(value)
  const hasValue = value !== null && value !== undefined && value !== ''

  async function copyValue() {
    try {
      await navigator.clipboard.writeText(displayValue)
      setCopyMessage(`${label} copied.`)
    } catch (error) {
      const reason = error instanceof Error ? error.message : 'Clipboard access was denied.'
      setCopyMessage(`Could not copy ${label.toLowerCase()}: ${reason}`)
    }
  }

  return (
    <div className="alert-details-dialog__detail">
      <dt>{label}</dt>
      <dd className="alert-details-dialog__value-row">
        <span>{displayValue}</span>
        <button
          type="button"
          className="alert-details-dialog__copy-button"
          onClick={copyValue}
          disabled={!hasValue}
          aria-label={`Copy ${label}`}
          title={hasValue ? `Copy ${label}` : `${label} has no value`}
        >
          Copy
        </button>
      </dd>
      {copyMessage && (
        <span className="alert-details-dialog__copy-message" role="status">{copyMessage}</span>
      )}
    </div>
  )
}

function AlertDetailsDialog({ alertId, onClose }) {
  const dialogRef = useRef(null)
  const [alert, setAlert] = useState(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) {
      dialog.showModal()
    }

    return () => dialog?.close()
  }, [])

  useEffect(() => {
    const controller = new AbortController()

    async function loadAlert() {
      try {
        const response = await fetch(`/api/alerts/${alertId}`, { signal: controller.signal })
        if (!response.ok) {
          throw new Error(`Loading alert details failed (${response.status}).`)
        }

        setAlert(await response.json())
        setError('')
      } catch (requestError) {
        if (requestError.name !== 'AbortError') {
          setError(requestError.message)
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoading(false)
        }
      }
    }

    loadAlert()
    return () => controller.abort()
  }, [alertId])

  function close() {
    onClose()
  }

  return (
    <dialog
      ref={dialogRef}
      className="alert-details-dialog"
      aria-labelledby="alert-details-title"
      onCancel={(event) => {
        event.preventDefault()
        close()
      }}
      onClick={(event) => {
        if (event.target === dialogRef.current) {
          close()
        }
      }}
    >
      <header className="alert-details-dialog__header">
        <div>
          <p className="alert-details-dialog__eyebrow">Alert details</p>
          <h2 id="alert-details-title">{alert?.event ?? `Alert #${alertId}`}</h2>
        </div>
        <button
          type="button"
          className="alert-details-dialog__close"
          onClick={close}
          aria-label="Close alert details"
        >
          ×
        </button>
      </header>

      {loading && <p className="alert-details-dialog__message">Loading alert details…</p>}
      {!loading && error && (
        <p className="alert-details-dialog__error" role="alert">{error}</p>
      )}
      {!loading && !error && alert && (
        <dl className="alert-details-dialog__details">
          <Detail label="Alert ID" value={alert.alertID} />
          <Detail label="Event" value={alert.event} />
          <Detail label="Status" value={alert.status} />
          <Detail label="Severity" value={alert.severity} />
          <Detail label="Priority" value={alert.priority} />
          <Detail label="Affected asset" value={alert.affectedAsset} />
          <Detail label="Organization ID" value={alert.klantID} />
          <Detail label="Assigned analyst" value={alert.assignedUserName} />
          <Detail label="Assigned user ID" value={alert.assignedUserId} />
          <Detail label="Detected" value={alert.detectionTime} />
          <Detail label="First response" value={alert.firstResponseTime} />
          <Detail label="Response SLA deadline" value={alert.responseSlaDeadline} />
          <Detail label="Resolution SLA deadline" value={alert.resolutionSlaDeadline} />
          <Detail label="Closed" value={alert.closedTime} />
        </dl>
      )}
    </dialog>
  )
}

export default AlertDetailsDialog
