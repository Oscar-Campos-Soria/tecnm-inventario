import assert from 'node:assert/strict'
import { test } from 'node:test'
import { isDark, nextMode, parseMode } from './theme.ts'

test('parseMode: valores guardados inválidos o ausentes caen en automático', () => {
  assert.equal(parseMode(null), 'auto')
  assert.equal(parseMode('basura'), 'auto')
  assert.equal(parseMode('dark'), 'dark')
  assert.equal(parseMode('light'), 'light')
})

test('isDark: automático sigue al sistema; claro y oscuro lo ignoran', () => {
  assert.equal(isDark('auto', true), true)
  assert.equal(isDark('auto', false), false)
  assert.equal(isDark('light', true), false)
  assert.equal(isDark('dark', false), true)
})

test('nextMode recorre los tres modos', () => {
  assert.equal(nextMode('auto'), 'light')
  assert.equal(nextMode('light'), 'dark')
  assert.equal(nextMode('dark'), 'auto')
})
