# Reglas de desarrollo frontend

## Patrones de diseño

- Usar Vue 3, Composition API, `<script setup lang="ts">`, TypeScript y Vite.
- Organizar por vertical slice: cada módulo (`src/modules/<modulo>/`) reúne sus `views/`, `components/`, composables, tipos, clientes HTTP (`api.ts`) y `specs/`.
- Exponer la API pública del módulo mediante `index.ts` (rutas y lo que otros módulos necesiten); nunca importar archivos internos de otro módulo.
- Mantener las rutas del módulo en `routes.ts` (vistas con carga diferida); `src/app/router/index.ts` las recoge con `import.meta.glob`.
- Mantener estado y lógica específicos dentro del módulo. Usar `shared/` solo para comportamiento transversal.
- Centralizar el cliente Axios y el tratamiento HTTP común (cookies, CSRF, renovación de sesión, ProblemDetails) en `src/shared/api/http.ts`; las llamadas de dominio van en el `api.ts` del módulo.
- Favorecer composición: props tipadas para configuración, slots para contenido y eventos o `v-model` para estado controlado.

## Especificaciones y documentación

- Aplicar SDD: actualizar la especificación correspondiente antes de cambiar comportamiento o contratos.
- Al preparar specs frontend, verificar la disponibilidad de la skill `grilling` y priorizarla para aclarar decisiones relevantes de producto, flujos o contratos; omitir la entrevista si el cambio es simple y claro. Si falta, informar y seguir la guía de [instalación y uso](../CONTRIBUTING.md#skill-grilling); aclarar de todos modos las decisiones pendientes.
- Documentar requisitos, flujos y criterios de aceptación de la UI en `src/modules/<modulo>/specs/<modulo>.spec.md`; el contrato de backend vive en `../backend/Modules/<Modulo>/specs/`.
- Reservar `AGENTS.md` para patrones y reglas de trabajo; no duplicar aquí contratos funcionales ni inventarios de funcionalidades.
- Consultar la [arquitectura frontend](../FRONTEND_ARCHITECTURE.md) al cambiar estructura y el [sistema de diseño](./DESIGN.md) al modificar UI.

## Componentes e interfaz

- Buscar y reutilizar componentes de `src/shared/components/` antes de crear controles o estilos locales. Extender su API cuando la necesidad sea compartida por varias vistas.
- Evitar duplicar estructura o estilos de componentes existentes; mantener lógica exclusiva en el módulo correspondiente.
- Usar `UiBasePage` como raíz del contenido de las páginas dentro del layout, con `fluid=true` por defecto; `:fluid="false"` centra el contenido cuando lo requiera la spec.
- Usar Tailwind CSS 4 con los tokens semánticos de `src/shared/styles/index.css` (`bg-card`, `text-foreground`, `border-border`…); no colores literales. Conservar coherencia visual TecNM y soporte claro/oscuro.
- Mantener semántica HTML, etiquetas visibles, navegación por teclado, foco visible y diseño responsive desde 375 px. Respetar `prefers-reduced-motion`.
- Prevenir envíos duplicados: toda operación asíncrona mutativa lleva guarda de reentrancia (`if (saving.value) return`) y deshabilita sus controles (`:disabled` o `loading` de `UiButton`) mientras se procesa.
- No agregar gestión global de estado ni dependencias sin uso directo que lo justifique.

## Convenciones

- Escribir identificadores, componentes, composables, tipos, archivos y rutas en inglés.
- Escribir textos visibles al usuario en español de México (es-MX), sin mezclar idiomas en una misma cadena.
- Tests co-localizados junto al código como `*.spec.ts` (`node --test`, solo lógica pura sin Vue ni DOM).
- Usar rutas de importación relativas; no hay alias en TypeScript ni Vite.
- Mantener credenciales y configuración sensible fuera de Git.

## Validación

Ejecutar desde la raíz del repositorio:

```bash
npm --prefix frontend run build
npm --prefix frontend test
(cd frontend && node scripts/check-layout.mjs)
```

Verificar los criterios de aceptación de las specs afectadas. Para cambios visuales, revisar responsive, accesibilidad y ambos temas.
