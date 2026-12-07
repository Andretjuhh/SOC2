import assert from 'node:assert/strict'
import test from 'node:test'

import {
  getHighestPriorityAlertId,
  getSlaOverviewMetrics,
} from '../getSlaOverviewMetrics.js'

const now = Date.parse('2026-12-03T10:00:00Z')

test('counts overdue response and unresolved resolution SLAs separately', () => {
  const alerts = [
    {
      firstResponseTime: null,
      detectionTime: '2026-12-03T08:00:00Z',
      responseSlaDeadline: '2026-12-03T09:00:00Z',
      resolutionSlaDeadline: '2026-12-03T12:00:00Z',
      closedTime: null,
    },
    {
      firstResponseTime: '2026-12-03T09:30:00Z',
      detectionTime: '2026-12-03T08:30:00Z',
      responseSlaDeadline: '2026-12-03T09:00:00Z',
      resolutionSlaDeadline: '2026-12-03T09:45:00Z',
      closedTime: null,
    },
    {
      firstResponseTime: null,
      detectionTime: '2026-12-03T08:00:00Z',
      responseSlaDeadline: '2026-12-03T09:00:00Z',
      resolutionSlaDeadline: '2026-12-03T09:00:00Z',
      closedTime: '2026-12-03T09:30:00Z',
    },
  ]

  assert.deepEqual(getSlaOverviewMetrics(alerts, now), {
    overdueResponseCount: 1,
    overdueResolutionCount: 1,
    nearestResponseDeadline: {
      deadline: '2026-12-03T09:00:00Z',
      timestamp: Date.parse('2026-12-03T09:00:00Z'),
      remainingPercent: -100,
    },
    nearestResolutionDeadline: {
      deadline: '2026-12-03T09:45:00Z',
      timestamp: Date.parse('2026-12-03T09:45:00Z'),
      remainingPercent: -20,
    },
  })
})

test('returns no nearest deadlines when alerts have no valid SLA timestamps', () => {
  assert.deepEqual(getSlaOverviewMetrics([{
    firstResponseTime: null,
    detectionTime: '2026-12-03T09:00:00Z',
    responseSlaDeadline: null,
    resolutionSlaDeadline: 'invalid',
    closedTime: null,
  }], now), {
    overdueResponseCount: 0,
    overdueResolutionCount: 0,
    nearestResponseDeadline: null,
    nearestResolutionDeadline: null,
  })
})

test('computes nearest deadline time as a percentage of its full SLA window', () => {
  const metrics = getSlaOverviewMetrics([{
    detectionTime: '2026-12-03T09:00:00Z',
    firstResponseTime: null,
    responseSlaDeadline: '2026-12-03T10:10:00Z',
    resolutionSlaDeadline: '2026-12-03T14:00:00Z',
    closedTime: null,
  }], now)

  assert.ok(Math.abs(metrics.nearestResponseDeadline.remainingPercent - 100 / 7) < 1e-10)
  assert.equal(metrics.nearestResolutionDeadline.remainingPercent, 80)
})

test('selects the highest-priority alert for the requested SLA stage', () => {
  const alerts = [
    {
      id: 1,
      severity: 'High',
      detectionTime: '2026-12-03T08:00:00Z',
      firstResponseTime: null,
      responseSlaDeadline: '2026-12-03T12:00:00Z',
      resolutionSlaDeadline: '2026-12-03T14:00:00Z',
      closedTime: null,
    },
    {
      id: 2,
      severity: 'Critical',
      detectionTime: '2026-12-03T08:00:00Z',
      firstResponseTime: '2026-12-03T09:00:00Z',
      responseSlaDeadline: '2026-12-03T09:00:00Z',
      resolutionSlaDeadline: '2026-12-03T13:00:00Z',
      closedTime: null,
    },
    {
      id: 3,
      severity: 'Critical',
      detectionTime: '2026-12-03T08:00:00Z',
      firstResponseTime: null,
      responseSlaDeadline: 'invalid',
      resolutionSlaDeadline: '2026-12-03T11:00:00Z',
      closedTime: null,
    },
  ]

  assert.equal(getHighestPriorityAlertId(alerts, 'response'), 1)
  assert.equal(getHighestPriorityAlertId(alerts, 'resolution'), 3)
})
