// Tests de la lógica pura de notificaciones (node --test). Ejecutar desde frontend/: npm test
import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { groupNotifications, groupTitle, shouldPlaySound } from './notificationsLogic.ts'

describe('groupNotifications', () => {
  test('agrupa por tipo conservando el orden y suma los no leídos', () => {
    const items = [
      { id: 1, type: 'ticket.assigned', readAt: null },
      { id: 2, type: 'incident.created', readAt: null },
      { id: 3, type: 'ticket.assigned', readAt: '2026-12-14T10:00:00Z' },
      { id: 4, type: 'ticket.assigned', readAt: null },
    ]
    const groups = groupNotifications(items)
    assert.deepEqual(
      groups.map((g) => ({ type: g.type, unread: g.unread, ids: g.items.map((i) => i.id) })),
      [
        { type: 'ticket.assigned', unread: 2, ids: [1, 3, 4] },
        { type: 'incident.created', unread: 1, ids: [2] },
      ],
    )
  })
})

describe('groupTitle', () => {
  test('nunca devuelve el nombre técnico del tipo', () => {
    for (const type of ['ticket.assigned', 'incident.created', 'maintenance.overdue', 'voucher.pending', 'tipo.desconocido']) {
      const title = groupTitle(type)
      assert.notEqual(title, type)
      assert.ok(!title.includes('.'), `el título no debe parecer un tipo técnico: ${title}`)
      assert.ok(title.length > 0)
    }
  })

  test('títulos conocidos en español', () => {
    assert.equal(groupTitle('ticket.assigned'), 'Tickets asignados')
    assert.equal(groupTitle('tipo.desconocido'), 'Avisos')
  })
})

describe('shouldPlaySound', () => {
  test('solo suena si la preferencia está activa y el contador subió', () => {
    assert.equal(shouldPlaySound(0, 1, true), true)
    assert.equal(shouldPlaySound(0, 1, false), false)
    assert.equal(shouldPlaySound(2, 2, true), false)
    assert.equal(shouldPlaySound(3, 1, true), false)
  })
})
