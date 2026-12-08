import assert from 'node:assert/strict'
import { test } from 'node:test'
import { filterAlerts, isAlertSlaOverdue } from '../filterAlerts.js'

const now = Date.parse('2026-12-07T12:00:00Z')

function alert(id, deadline, closedTime = null) {
  return {
    id,
    type: `Alert ${id}`,
    target: 'server',
    severity: 'High',
    applicableSlaDeadline: deadline,
    closedTime,
  }
}

test('puts open alerts with expired applicable SLAs first', () => {
  const alerts = [
    alert(1, '2026-12-07T13:00:00Z'),
    alert(2, '2026-12-07T11:00:00Z'),
    alert(3, '2026-12-07T10:00:00Z'),
  ]

  assert.deepEqual(
    filterAlerts(alerts, '', 'All events', now).map(({ id }) => id),
    [2, 3, 1],
  )
})

test('does not prioritize closed alerts or alerts without a valid deadline', () => {
  const alerts = [
    alert(1, '2026-12-07T11:00:00Z', '2026-12-07T11:30:00Z'),
    alert(2, null),
    alert(3, '2026-12-07T12:30:00Z'),
  ]

  assert.deepEqual(
    filterAlerts(alerts, '', 'All events', now).map(({ id }) => id),
    [1, 2, 3],
  )
})

test('applies filters before ordering overdue alerts', () => {
  const alerts = [
    alert(1, '2026-12-07T13:00:00Z'),
    { ...alert(2, '2026-12-07T11:00:00Z'), severity: 'Critical' },
  ]

  assert.deepEqual(
    filterAlerts(alerts, '', 'High', now).map(({ id }) => id),
    [1],
  )
})

test('searches alert source IPs and observable values', () => {
  const alerts = [
    { ...alert(1, null), sourceIp: '198.51.100.10' },
    { ...alert(2, null), observables: [{ value: 'ioc.example' }] },
  ]

  assert.deepEqual(filterAlerts(alerts, '198.51.100.10', 'All events', now).map(({ id }) => id), [1])
  assert.deepEqual(filterAlerts(alerts, 'ioc.example', 'All events', now).map(({ id }) => id), [2])
})

test('updates alert ordering when live time crosses an SLA deadline', () => {
  const deadline = now + 60_000
  const highAlert = alert(1, new Date(deadline).toISOString())
  const criticalAlert = {
    ...alert(2, new Date(deadline + 60_000).toISOString()),
    severity: 'Critical',
  }
  const alerts = [criticalAlert, highAlert]

  assert.deepEqual(
    filterAlerts(alerts, '', 'All events', deadline - 1).map(({ id }) => id),
    [2, 1],
  )
  assert.equal(isAlertSlaOverdue(highAlert, deadline - 1), false)

  assert.deepEqual(
    filterAlerts(alerts, '', 'All events', deadline).map(({ id }) => id),
    [1, 2],
  )
  assert.equal(isAlertSlaOverdue(highAlert, deadline), true)
})
