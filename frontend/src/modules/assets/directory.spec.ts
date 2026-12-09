import assert from 'node:assert/strict'
import test from 'node:test'
import { resolveDirectoryUser } from './directory.ts'

const base = { centralUserId: 'c1', fullName: 'Ana Pérez', email: 'a@x.mx', enrollmentNumber: null, career: null, semester: null, localUserId: null }

test('con localUserId no llama a import', async () => {
  let calls = 0
  const r = await resolveDirectoryUser({ ...base, localUserId: 7 }, async () => { calls++; throw new Error('no') })
  assert.equal(calls, 0)
  assert.deepEqual(r, { userId: 7, fullName: 'Ana Pérez', created: false })
})

test('sin localUserId importa y usa userId devuelto', async () => {
  const r = await resolveDirectoryUser(base, async (id) => ({ userId: 9, fullName: 'Ana Pérez', email: 'a@x.mx', created: id === 'c1' }))
  assert.deepEqual(r, { userId: 9, fullName: 'Ana Pérez', created: true })
})
