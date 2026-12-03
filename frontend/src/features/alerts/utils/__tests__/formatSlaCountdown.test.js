import assert from 'node:assert/strict'
import test from 'node:test'

import { formatSlaCountdown } from '../formatSlaCountdown.js'

const now = Date.parse('2026-12-03T10:00:00Z')

test('formats remaining SLA time and marks deadlines within an hour', () => {
  assert.deepEqual(
    formatSlaCountdown('2026-12-03T11:30:00Z', now),
    { label: '1h 30m', state: 'remaining' },
  )
  assert.deepEqual(
    formatSlaCountdown('2026-12-03T10:45:00Z', now),
    { label: '45m', state: 'dueSoon' },
  )
})

test('marks passed SLA deadlines as overdue', () => {
  assert.deepEqual(
    formatSlaCountdown('2026-12-03T09:00:00Z', now),
    { label: 'Overdue by 1h', state: 'overdue' },
  )
})

test('handles missing and invalid SLA deadlines', () => {
  assert.deepEqual(formatSlaCountdown(null, now), { label: 'No deadline', state: 'unavailable' })
  assert.deepEqual(formatSlaCountdown('not a date', now), { label: 'No deadline', state: 'unavailable' })
})
