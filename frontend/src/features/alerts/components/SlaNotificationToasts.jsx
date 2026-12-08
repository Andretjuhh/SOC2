import { useEffect } from 'react'
import { Link } from 'react-router-dom'

const AUTO_DISMISS_MS = 8000

function SlaNotificationToast({ notification, onDismiss }) {
  useEffect(() => {
    const timeoutId = window.setTimeout(
      () => onDismiss(notification.id),
      AUTO_DISMISS_MS,
    )

    return () => window.clearTimeout(timeoutId)
  }, [notification.id, onDismiss])

  const stageLabel = notification.stage === 'response' ? 'Response' : 'Resolution'

  return (
    <article className="sla-notification-toast" role="status" aria-live="polite">
      <Link
        className="sla-notification-toast__content"
        to="/alerts"
        state={{
          resetAlertFilters: true,
          highlightAlertId: notification.alertId,
        }}
        aria-label={`Open ${notification.alertName} in active alerts`}
      >
        <strong>{stageLabel} SLA warning</strong>
        <p>
          {notification.alertName} has reached the {notification.threshold}% warning level
          ({notification.remainingPercent}% time remaining).
        </p>
      </Link>
      <button
        className="sla-notification-toast__dismiss"
        type="button"
        aria-label={`Dismiss ${stageLabel.toLowerCase()} SLA warning for ${notification.alertName}`}
        onClick={() => onDismiss(notification.id)}
      >
        <span aria-hidden="true">×</span>
      </button>
    </article>
  )
}

function SlaNotificationToasts({ notifications, onDismiss }) {
  if (notifications.length === 0) {
    return null
  }

  return (
    <div className="sla-notification-stack" aria-label="SLA notifications">
      {notifications.map((notification) => (
        <SlaNotificationToast
          key={notification.id}
          notification={notification}
          onDismiss={onDismiss}
        />
      ))}
    </div>
  )
}

export default SlaNotificationToasts
