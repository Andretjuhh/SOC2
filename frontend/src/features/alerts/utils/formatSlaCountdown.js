function formatDuration(milliseconds) {
  const totalMinutes = Math.ceil(milliseconds / 60000)
  const days = Math.floor(totalMinutes / 1440)
  const hours = Math.floor((totalMinutes % 1440) / 60)
  const minutes = totalMinutes % 60

  return [
    days > 0 ? `${days}d` : null,
    hours > 0 ? `${hours}h` : null,
    minutes > 0 ? `${minutes}m` : null,
  ].filter(Boolean).join(' ')
}

export function formatSlaCountdown(deadline, now = Date.now()) {
  if (deadline === null || deadline === undefined || deadline === '') {
    return { label: 'No deadline', state: 'unavailable' }
  }

  const deadlineTime = Date.parse(deadline)
  if (Number.isNaN(deadlineTime)) {
    return { label: 'No deadline', state: 'unavailable' }
  }

  const difference = deadlineTime - now
  if (difference <= 0) {
    return {
      label: Math.abs(difference) < 60000
        ? 'Overdue just now'
        : `Overdue by ${formatDuration(Math.abs(difference))}`,
      state: 'overdue',
    }
  }

  return {
    label: formatDuration(difference),
    state: difference <= 60 * 60 * 1000 ? 'dueSoon' : 'remaining',
  }
}
