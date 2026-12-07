import { useCallback, useEffect, useRef, useState } from 'react'

import { getSlaThresholdNotifications } from '../utils/getSlaThresholdNotifications'

export default function useSlaNotifications(alerts, now) {
  const progressBySla = useRef(new Map())
  const [notifications, setNotifications] = useState([])

  useEffect(() => {
    const newNotifications = getSlaThresholdNotifications(
      alerts,
      now,
      progressBySla.current,
    )

    if (newNotifications.length > 0) {
      setNotifications((current) => [...current, ...newNotifications])
    }
  }, [alerts, now])

  const dismissNotification = useCallback((notificationId) => {
    setNotifications((current) =>
      current.filter((notification) => notification.id !== notificationId))
  }, [])

  return { notifications, dismissNotification }
}
