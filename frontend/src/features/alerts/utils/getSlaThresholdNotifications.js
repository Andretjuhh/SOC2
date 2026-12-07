export const SLA_WARNING_THRESHOLDS = [20, 10, 1]

function getActiveSla(alert) {
  const isResponseStage = !alert.firstResponseTime

  return {
    stage: isResponseStage ? 'response' : 'resolution',
    deadline: isResponseStage ? alert.responseSlaDeadline : alert.resolutionSlaDeadline,
  }
}

function createNotification(alert, stage, threshold, remainingPercent, key) {
  return {
    id: `${key}:${threshold}`,
    alertId: alert.id,
    alertName: alert.type,
    stage,
    threshold,
    remainingPercent: Math.max(0, Math.ceil(remainingPercent)),
  }
}

export function getSlaThresholdNotifications(alerts, now, progressBySla) {
  const notifications = []

  for (const alert of alerts) {
    if (alert.closedTime) {
      continue
    }

    const { stage, deadline } = getActiveSla(alert)
    const detectedAt = Date.parse(alert.detectionTime)
    const deadlineAt = Date.parse(deadline)

    if (
      Number.isNaN(detectedAt)
      || Number.isNaN(deadlineAt)
      || deadlineAt <= detectedAt
    ) {
      continue
    }

    const remainingPercent = ((deadlineAt - now) / (deadlineAt - detectedAt)) * 100
    const key = `${alert.id}:${stage}:${deadlineAt}`
    const progress = progressBySla.get(key)

    if (progress === undefined) {
      const initialThreshold = [...SLA_WARNING_THRESHOLDS]
        .sort((left, right) => left - right)
        .find((threshold) => remainingPercent > 0 && remainingPercent <= threshold)
      const notifiedThresholds = new Set()

      if (initialThreshold !== undefined) {
        notifiedThresholds.add(initialThreshold)
        notifications.push(
          createNotification(alert, stage, initialThreshold, remainingPercent, key),
        )
      }

      progressBySla.set(key, { remainingPercent, notifiedThresholds })
      continue
    }

    if (remainingPercent < progress.remainingPercent) {
      for (const threshold of SLA_WARNING_THRESHOLDS) {
        const crossedThreshold = progress.remainingPercent > threshold
          && remainingPercent <= threshold
        const alreadyNotified = progress.notifiedThresholds.has(threshold)

        if (crossedThreshold && !alreadyNotified) {
          progress.notifiedThresholds.add(threshold)
          notifications.push(
            createNotification(alert, stage, threshold, remainingPercent, key),
          )
        }
      }
    }

    progress.remainingPercent = remainingPercent
  }

  return notifications
}
