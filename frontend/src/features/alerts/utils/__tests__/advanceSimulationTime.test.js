import assert from 'node:assert/strict'
import test from 'node:test'

import { advanceSimulationTime } from '../advanceSimulationTime.js'

test('advances one simulated day in ten real seconds at 8640x', () => {
  const start = Date.parse('2026-12-03T10:00:00Z')
  const end = advanceSimulationTime(start, 10000, 8640)

  assert.equal(end - start, 24 * 60 * 60 * 1000)
})
