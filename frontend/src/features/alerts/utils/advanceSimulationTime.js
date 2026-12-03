export function advanceSimulationTime(simulatedNow, elapsedRealMilliseconds, speedMultiplier) {
  return simulatedNow + elapsedRealMilliseconds * speedMultiplier
}
