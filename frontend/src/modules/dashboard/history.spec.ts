// Tests de la lógica pura de las gráficas (node --test). Ejecutar desde frontend/: npm test
import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { monthLabel, niceScale } from './history.ts'

describe('niceScale', () => {
  test('el tope cubre el máximo con números redondos', () => {
    assert.deepEqual(niceScale(7), { top: 10, ticks: [0, 5, 10] })
    assert.deepEqual(niceScale(10), { top: 10, ticks: [0, 5, 10] })
    assert.deepEqual(niceScale(37), { top: 40, ticks: [0, 20, 40] })
    assert.deepEqual(niceScale(180), { top: 200, ticks: [0, 100, 200] })
  })

  test('valores chicos y cero no producen decimales ni eje vacío', () => {
    assert.deepEqual(niceScale(1), { top: 2, ticks: [0, 1, 2] })
    assert.deepEqual(niceScale(3), { top: 4, ticks: [0, 2, 4] })
    assert.deepEqual(niceScale(0), { top: 4, ticks: [0, 2, 4] })
  })

  test('el tope nunca queda por debajo del máximo', () => {
    for (let max = 1; max <= 2000; max += 7) assert.ok(niceScale(max).top >= max, `max ${max}`)
  })
})

describe('monthLabel', () => {
  test('abrevia el mes y opcionalmente agrega el año', () => {
    assert.equal(monthLabel('2026-11'), 'nov')
    assert.equal(monthLabel('2027-01', true), 'ene 2027')
  })
})
