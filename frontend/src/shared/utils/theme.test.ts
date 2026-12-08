import assert from 'node:assert/strict'
import { test } from 'node:test'
import { isDark, parseMode, toggledMode } from './theme.ts'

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

test('toggledMode siempre cambia lo que se ve', () => {
  assert.equal(toggledMode('auto', false), 'dark')
  assert.equal(toggledMode('auto', true), 'light')
  assert.equal(toggledMode('light', true), 'dark')
  assert.equal(toggledMode('dark', false), 'light')
})
