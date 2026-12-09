// Valida la estructura del frontend: UiBasePage, módulos (views/ + index.ts), imports entre
// módulos por su API pública y tests co-localizados *.spec.ts. Uso: node scripts/check-layout.mjs
import assert from 'node:assert/strict'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join, sep } from 'node:path'
import vue from '@vitejs/plugin-vue'
import { createSSRApp, h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import { createServer } from 'vite'

const modulesDir = 'src/modules'
const walk = (dir) =>
  readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(join(dir, e.name)) : [join(dir, e.name)]))
const modules = readdirSync(modulesDir, { withFileTypes: true }).filter((e) => e.isDirectory()).map((e) => e.name)

for (const m of modules) {
  const dir = join(modulesDir, m)
  assert.ok(!existsSync(join(dir, 'pages')), `${m}: usa views/, no pages/`)
  if (existsSync(join(dir, 'routes.ts')) || existsSync(join(dir, 'views'))) {
    assert.ok(existsSync(join(dir, 'index.ts')), `${m}: falta index.ts (API pública)`)
    assert.ok(existsSync(join(dir, 'specs', `${m}.spec.md`)), `${m}: falta specs/${m}.spec.md`)
  }
  // Las vistas dentro del layout abren con UiBasePage (el login usa AuthLayout).
  const views = join(dir, 'views')
  if (existsSync(views)) {
    for (const f of readdirSync(views).filter((n) => n.endsWith('.vue') && n !== 'LoginPage.vue')) {
      assert.ok(readFileSync(join(views, f), 'utf8').includes('<UiBasePage'), `${m}/views/${f}: debe usar UiBasePage como raíz`)
    }
  }
}

// Un módulo solo importa a otro por su index.ts, nunca por sus archivos internos.
for (const file of walk('src').filter((f) => /\.(ts|vue)$/.test(f))) {
  const own = file.split(sep).join('/').match(/^src\/modules\/([^/]+)\//)?.[1]
  for (const [, spec] of readFileSync(file, 'utf8').matchAll(/from '((?:\.\.?\/)+[^']*)'/g)) {
    const target = join(file, '..', spec).split(sep).join('/').match(/^src\/modules\/([^/]+)\/(.+)/)
    if (target && target[1] !== own) assert.fail(`${file}: importa ${spec}; usa modules/${target[1]}/index.ts`)
  }
}

for (const f of walk('src')) assert.ok(!f.endsWith('.test.ts'), `${f}: los tests se llaman *.spec.ts`)

// UiBasePage: fluid por defecto; fluid=false centra el contenido.
const server = await createServer({
  configFile: false,
  plugins: [vue()],
  server: { middlewareMode: true, hmr: false, ws: false },
  optimizeDeps: { noDiscovery: true, include: [] },
})
try {
  const { default: BasePage } = await server.ssrLoadModule('/src/shared/components/UiBasePage.vue')
  const render = (props) => renderToString(createSSRApp({ render: () => h(BasePage, props, { default: () => h('p', 'Contenido') }) }))
  const fluid = await render({})
  assert.ok(fluid.includes('Contenido') && !fluid.includes('base-page--centered'))
  assert.ok((await render({ fluid: false })).includes('base-page--centered'))
  console.log(`Layout: ${modules.length} módulos revisados, UiBasePage fluido y centrado correctos.`)
} finally {
  await server.close()
}
