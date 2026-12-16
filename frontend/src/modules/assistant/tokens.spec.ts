import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { GREETINGS, conversationLabel, conversationTokens, pickGreeting, tokenLabel } from './tokens.ts'

describe('tokens del chat', () => {
  test('formatea con separador de miles es-MX', () => {
    assert.equal(tokenLabel(1834), '1,834 tokens')
    assert.equal(tokenLabel(1), '1 token')
  })
  test('caché y campos ausentes', () => {
    assert.equal(tokenLabel(0, true), 'desde caché · 0 tokens')
    assert.equal(tokenLabel(undefined), '0 tokens')
  })
  test('suma la conversación ignorando faltantes', () => {
    assert.equal(conversationTokens([{ tokens: 1000 }, {}, { tokens: 4210 }]), 5210)
    assert.equal(conversationLabel(5210), 'Esta conversación: 5,210 tokens')
  })
  test('saludo dentro de rango', () => {
    assert.equal(pickGreeting(() => 0), GREETINGS[0])
    assert.equal(pickGreeting(() => 0.999999), GREETINGS[GREETINGS.length - 1])
  })
})
