// Tests de la lógica pura de mensajes de error (node --test, sin paquetes). Ejecutar desde frontend/: npm test
import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { parseRetryAfter, problemFrom, rateLimitMessage, statusMessage } from './problem.ts'

describe('problemFrom', () => {
  test('error del backend con errors: primer mensaje de campo', () => {
    const body = { title: 'Error de validación', status: 400, detail: 'Se produjeron…', errors: { Username: ['Ese nombre de usuario ya está en uso.'] } }
    const p = problemFrom(400, body, null)
    assert.equal(p.message, 'Ese nombre de usuario ya está en uso.')
    assert.deepEqual(p.errors, body.errors)
  })

  test('error del backend sin errors: detail', () => {
    assert.equal(problemFrom(409, { detail: 'Ya existe un usuario con ese correo.' }, null).message, 'Ya existe un usuario con ese correo.')
  })

  test('ProblemDetails automático de ASP.NET (sin detail): texto por estado, descarta title y errors', () => {
    const body = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1', title: 'One or more validation errors occurred.', status: 400, errors: { $: ['Expected depth…'] } }
    const p = problemFrom(400, body, null)
    assert.equal(p.message, 'Los datos enviados no son válidos.')
    assert.equal(p.errors, undefined)
  })

  test('sin cuerpo: texto por estado (403 de política, 413 de proxy, 5xx)', () => {
    assert.equal(problemFrom(403, undefined, null).message, 'No tienes permiso para realizar esta acción.')
    assert.equal(problemFrom(413, undefined, null).message, 'El archivo supera el tamaño máximo permitido.')
    assert.equal(problemFrom(502, undefined, null).message, 'Ocurrió un error en el servidor.')
    assert.equal(problemFrom(418, undefined, null).message, 'No se pudo completar la solicitud.')
  })

  test('429 con Retry-After: segundos y singular', () => {
    assert.deepEqual(problemFrom(429, { detail: 'Demasiados intentos…' }, '42'), {
      message: 'Demasiados intentos. Espera 42 segundos.',
      retryAfterSeconds: 42,
    })
    assert.equal(problemFrom(429, undefined, '1').message, 'Demasiados intentos. Espera 1 segundo.')
  })

  test('429 sin Retry-After: mensaje genérico', () => {
    const p = problemFrom(429, undefined, null)
    assert.equal(p.message, 'Demasiados intentos. Espera unos minutos e inténtalo de nuevo.')
    assert.equal(p.retryAfterSeconds, undefined)
  })
})

describe('auxiliares', () => {
  test('parseRetryAfter solo acepta segundos', () => {
    assert.equal(parseRetryAfter('30'), 30)
    assert.equal(parseRetryAfter(' 5 '), 5)
    assert.equal(parseRetryAfter('Wed, 21 Oct 2026 07:28:00 GMT'), undefined)
    assert.equal(parseRetryAfter('-3'), undefined)
    assert.equal(parseRetryAfter(null), undefined)
  })

  test('rateLimitMessage y statusMessage', () => {
    assert.equal(rateLimitMessage(2), 'Demasiados intentos. Espera 2 segundos.')
    assert.equal(statusMessage(404), 'No se encontró lo que buscas.')
    assert.equal(statusMessage(409), 'Hubo un conflicto con los datos actuales. Recarga e inténtalo de nuevo.')
  })
})
