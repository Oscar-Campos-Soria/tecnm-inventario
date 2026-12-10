// Tests de la lógica de la pantalla Usuarios (node --test). Ejecutar desde frontend/: npm test
import { describe, test } from 'node:test'
import assert from 'node:assert/strict'
import { ASSIGNABLE_ROLES, confirmRoleChange, roleLabel, roleOptionsFor } from './roles.ts'
import type { UserAccount } from './types.ts'

function account(over: Partial<UserAccount> = {}): UserAccount {
  return {
    userId: 7, username: 'ana', fullName: 'Ana Pérez', email: 'ana@test.local',
    roleCode: 'USUARIO_GENERAL', status: 'activo', version: 3, canAssignRole: true, ...over,
  }
}

describe('pantalla Usuarios', () => {
  test('solo se asigna TECNICO o USUARIO_GENERAL (ADMIN sale de ADMIN_EMAILS)', () => {
    assert.deepEqual([...ASSIGNABLE_ROLES], ['TECNICO', 'USUARIO_GENERAL'])
  })

  test('una cuenta ADMIN o la propia no tiene selector', () => {
    assert.deepEqual(roleOptionsFor(account({ roleCode: 'ADMIN', canAssignRole: false })), [])
    assert.deepEqual(roleOptionsFor(account({ canAssignRole: false })), [])
    assert.deepEqual(roleOptionsFor(account()).map((o) => o.value), ['TECNICO', 'USUARIO_GENERAL'])
  })

  test('etiquetas legibles; ADMIN dice que viene de la configuración', () => {
    assert.equal(roleLabel('TECNICO'), 'Técnico')
    assert.equal(roleLabel('USUARIO_GENERAL'), 'Usuario general')
    assert.equal(roleLabel('ADMIN'), 'Administrador por configuración')
    assert.equal(roleLabel('OTRO'), 'OTRO')
  })

  test('la confirmación nombra a la persona y lo que cambia', () => {
    const text = confirmRoleChange(account(), 'TECNICO')
    assert.ok(text.includes('Ana Pérez'))
    assert.ok(text.includes('Técnico'))
    assert.ok(text.includes('todos los tickets'))
    assert.ok(confirmRoleChange(account({ roleCode: 'TECNICO' }), 'USUARIO_GENERAL').includes('solo sus propios tickets'))
  })
})
