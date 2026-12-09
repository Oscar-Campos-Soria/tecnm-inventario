# Sistema de diseño — TecNM Tickets and Inv

Fuente de verdad: `src/shared/styles/index.css` (tokens en `@theme`, paleta oscura en `:root.dark`) y los componentes de `src/shared/components/`. Estilos con Tailwind CSS 4; los tokens se consumen como utilidades semánticas (`bg-card`, `text-foreground`, `border-border`, `text-accent-ink`…). No usar colores literales en vistas ni componentes.

## Principios

- Cobalto institucional TecNM como identidad; blanco y tinta para todo lo demás.
- El color vivo pertenece a los **estados del equipo** (`state-*`) y a lo que se puede hacer (`accent`).
- El estado nunca se comunica solo con color: va con texto y símbolo (ver chips).
- Accesible: contraste AA, foco visible, objetivos táctiles de 44 px, responsive desde 375 px, `prefers-reduced-motion` respetado.

## Tipografía

`Archivo` (variable, ancho y peso) para texto (`font-sans`) y títulos (`font-display`, más anchos). Cargada desde Google Fonts en `index.css`.

## Tokens de color (claro)

| Grupo | Tokens |
| --- | --- |
| Marca | `primary #15349b`, `secondary #2e3f78`, `on-primary` |
| Acción | `accent #2457ff`, `accent-hover #1741d6`, `on-accent`, `accent-ink` (acento como texto) |
| Superficies | `background #f4f6fc`, `card #fff`, `muted #e9eefc`, `border #d3dbef`, `foreground #0c1a47`, `muted-foreground #4b587a`, `card-foreground` |
| Navegación | `sidebar #0f2e8c`, `sidebar-foreground`, `sidebar-muted`, `sidebar-hover` |
| Semánticos | `success #007a5c`, `warning #855000`, `destructive #cf1740` (`on-destructive`, `destructive-ink` para texto), `priority-high #c03f00` |
| Estado del equipo (relleno) | `state-available`, `state-assigned`, `state-maintenance`, `state-fault`, `state-disposed` |
| Foco | `ring` |

Los `state-*` son rellenos (barras, puntos, franjas); para texto se usan `success`, `warning`, `destructive-ink` y `accent-ink`, que cumplen 4.5:1. El ámbar (`state-maintenance`) no llega a 3:1 sobre blanco: siempre va con texto o símbolo.

## Temas claro y oscuro

- Modo oscuro por clase: `.dark` en `<html>` (variante `dark:` de Tailwind vía `@custom-variant`).
- `useTheme` (`shared/hooks`) alterna Automático / Claro / Oscuro, sigue `prefers-color-scheme` en vivo y guarda la preferencia en `localStorage`; `index.html` aplica la clase antes de pintar para evitar parpadeo. `ThemeToggle` es el control.
- La paleta oscura redefine los mismos tokens (fondo `#0d111d`, tarjetas `#151a2b`, acentos aclarados). Siempre usar tokens para que ambos temas funcionen; la impresión sale siempre en claro.

## Componentes compartidos (`src/shared/components/`)

| Componente | Uso |
| --- | --- |
| `UiBasePage` | Raíz del contenido de cada página dentro del layout. `fluid` (defecto `true`) usa todo el ancho; `:fluid="false"` centra con `--page-max-width` |
| `UiButton` | Variantes `primary`, `secondary` (defecto), `danger`, `ghost`; `loading` deshabilita y muestra indicador; `disabled`/`aria-*` por atributos |
| `UiField` | Par etiqueta/valor de solo lectura (`value` o slot, `multiline`) |
| `UiLoading` | Estado de carga accesible (texto para lectores de pantalla) |
| `UiModal` | Diálogo nativo `<dialog>` (`open`, `title`, evento `close`); bloqueo de foco y Escape del navegador |
| `UiConfirmHost` + `useConfirm` | Confirmación global (`confirmDialog`), variante peligrosa para borrados |
| `ThemeToggle` | Selector de tema |
| `BrandMark`, `NavIcon` | Marca y iconos de navegación (trazos SVG) |
| `AssetTag` | Etiqueta imprimible del activo (`.asset-tag`, `.tag-line`) |
| `ActivityTimeline`, `AuditChanges`, `DocumentList` | Línea de tiempo, cambios de auditoría y evidencias adjuntas |

Antes de crear un control o estilo local, buscar aquí; si la necesidad es de varias vistas, extender el componente.

## Clases de componente (`@layer components`)

- Chips de estado: `chip` + `chip-success`, `chip-info`, `chip-warning`, `chip-danger`, `chip-alert`, `chip-neutral`; cada uno con símbolo propio (`--chip-shape`) además del color. `chip-plain` para datos que no son estado (tipo, prioridad).
- `skeleton-line` (carga), `bar-grow` y `band-reveal` (gráficas), `page-enter` (entrada de página), `ticket-slip`/`ticket-line` (comprobante).

## Patrones de interfaz

- Campos y controles: mínimo 44 px de alto, borde `border-border`, fondo `bg-background`; foco con anillo `ring` (global `:focus-visible`).
- Tarjetas y secciones: `rounded-lg border border-border bg-card`.
- Acciones destructivas: `UiButton variant="danger"` más confirmación con `confirmDialog`.
- Acciones mutativas: botón deshabilitado o `loading` mientras se procesa, más guarda de reentrancia en el handler.
- Errores: `role="alert"` con `text-destructive-ink`; vacío y carga siempre con mensaje (`UiLoading`, `skeleton-line`).
- Movimiento: transiciones cortas (`--ease-firm`); `prefers-reduced-motion` las reduce a casi cero.
