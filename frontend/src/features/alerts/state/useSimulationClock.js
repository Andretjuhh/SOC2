import { useEffect, useState } from 'react'
import { advanceSimulationTime } from '../utils/advanceSimulationTime'

export const SIMULATION_SPEEDS = [1, 60, 3600, 8640]

export default function useSimulationClock() {
  const [now, setNow] = useState(Date.now)
  const [speedMultiplier, setSpeedMultiplier] = useState(1)

  useEffect(() => {
    let previousRealTime = Date.now()
    const timerId = window.setInterval(() => {
      const currentRealTime = Date.now()
      const elapsedRealTime = currentRealTime - previousRealTime
      previousRealTime = currentRealTime
      setNow((currentTime) =>
        advanceSimulationTime(currentTime, elapsedRealTime, speedMultiplier))
    }, 1000)

    return () => window.clearInterval(timerId)
  }, [speedMultiplier])

  return { now, speedMultiplier, setSpeedMultiplier }
}
