import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { ageLabel, barPercent, dayLabel, formatHours, linePoints, timeAgo, trendTotals } from './panel.ts'

describe('timeAgo', () => {
  test('segundos, minutos y horas', () => {
    assert.equal(timeAgo(1000, 4000), 'justo ahora')
    assert.equal(timeAgo(0, 30_000), 'hace 30 s')
    assert.equal(timeAgo(0, 5 * 60_000), 'hace 5 min')
    assert.equal(timeAgo(0, 2 * 3600_000), 'hace 2 h')
    assert.equal(timeAgo(5000, 0), 'justo ahora')
  })
})

describe('formatHours', () => {
  test('elige la unidad legible', () => {
    assert.equal(formatHours(null), '—')
    assert.equal(formatHours(0.25), '15 min')
    assert.equal(formatHours(3.46), '3.5 h')
    assert.equal(formatHours(72), '3 días')
  })
})

describe('ageLabel', () => {
  test('minutos, horas y días', () => {
    const now = Date.parse('2026-12-08T12:00:00Z')
    assert.equal(ageLabel('2026-12-08T11:40:00Z', now), '20 min')
    assert.equal(ageLabel('2026-12-08T07:00:00Z', now), '5 h')
    assert.equal(ageLabel('2026-12-05T12:00:00Z', now), '3 d')
  })
})

describe('barPercent', () => {
  test('relativo al mayor, con piso visible', () => {
    assert.equal(barPercent(0, 10), 0)
    assert.equal(barPercent(10, 10), 100)
    assert.equal(barPercent(1, 1000), 2)
    assert.equal(barPercent(5, 0), 0)
  })
})

describe('linePoints', () => {
  test('mapea valores al viewBox con y invertida', () => {
    assert.equal(linePoints([0, 5, 10], 100, 50, 10), '0,50 50,25 100,0')
    assert.equal(linePoints([], 100, 50, 10), '')
    assert.equal(linePoints([3], 100, 50, 0), '0,50')
  })
})

test('dayLabel y trendTotals', () => {
  assert.equal(dayLabel('2026-12-08'), '8 dic')
  assert.deepEqual(trendTotals([{ date: 'a', created: 2, closed: 1 }, { date: 'b', created: 3, closed: 0 }]), { created: 5, closed: 1 })
})
