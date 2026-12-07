import assert from 'node:assert/strict'
import { test } from 'node:test'
import { getSlaThresholdNotifications } from '../getSlaThresholdNotifications.js'

const start = Date.parse('2026-12-07T10:00:00Z')
const duration = 10 * 60 * 60 * 1000

function alert(overrides = {}) {
  return {
    id: 'alert-1',
    type: 'Suspicious login',
    detectionTime: new Date(start).toISOString(),
    firstResponseTime: null,
    responseSlaDeadline: new Date(start + duration).toISOString(),
    resolutionSlaDeadline: new Date(start + duration * 2).toISOString(),
    closedTime: null,
    ...overrides,
  }
}

test('notifies once when an active response SLA crosses 20%, 10%, and 1%', () => {
  const progressBySla = new Map()
  const responseAlert = alert()

  assert.deepEqual(
    getSlaThresholdNotifications([responseAlert], start + duration * 0.75, progressBySla),
    [],
  )
  assert.deepEqual(
    getSlaThresholdNotifications([responseAlert], start + duration * 0.8, progressBySla)
      .map(({ threshold, stage }) => ({ threshold, stage })),
    [{ threshold: 20, stage: 'response' }],
  )
  assert.deepEqual(
    getSlaThresholdNotifications([responseAlert], start + duration * 0.9, progressBySla)
      .map(({ threshold }) => threshold),
    [10],
  )
  assert.deepEqual(
    getSlaThresholdNotifications([responseAlert], start + duration * 0.99, progressBySla)
      .map(({ threshold }) => threshold),
    [1],
  )
  assert.deepEqual(
    getSlaThresholdNotifications([responseAlert], start + duration * 0.995, progressBySla),
    [],
  )
})

test('uses the resolution SLA after first response and emits missed thresholds', () => {
  const progressBySla = new Map()
  const respondedAlert = alert({
    firstResponseTime: new Date(start + duration * 0.5).toISOString(),
  })

  assert.deepEqual(
    getSlaThresholdNotifications(
      [respondedAlert],
      start + duration * 1.4,
      progressBySla,
    ).map(({ threshold, stage }) => ({ threshold, stage })),
    [],
  )
  assert.deepEqual(
    getSlaThresholdNotifications(
      [respondedAlert],
      start + duration * 2.01,
      progressBySla,
    ).map(({ threshold, stage }) => ({ threshold, stage })),
    [
      { threshold: 20, stage: 'resolution' },
      { threshold: 10, stage: 'resolution' },
      { threshold: 1, stage: 'resolution' },
    ],
  )
})

test('does not notify for closed alerts or invalid SLA deadlines', () => {
  const progressBySla = new Map()
  const alerts = [
    alert({ closedTime: new Date(start + duration * 0.5).toISOString() }),
    alert({ id: 'invalid-deadline', responseSlaDeadline: 'not-a-date' }),
    alert({ id: 'already-overdue', responseSlaDeadline: new Date(start - 1).toISOString() }),
    alert({ id: 'expired-but-valid' }),
  ]

  assert.deepEqual(
    getSlaThresholdNotifications(alerts, start + duration + 1, progressBySla),
    [],
  )
})
