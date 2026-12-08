<script setup lang="ts">
type UiButtonVariant = 'primary' | 'secondary' | 'danger' | 'ghost'

withDefaults(
  defineProps<{
    variant?: UiButtonVariant
    type?: 'button' | 'submit'
    // En curso: deshabilita, avisa a lectores de pantalla y muestra un indicador.
    loading?: boolean
  }>(),
  { variant: 'secondary', type: 'button' },
)

const variantClasses: Record<UiButtonVariant, string> = {
  primary:
    'bg-accent font-semibold text-on-accent hover:bg-accent-hover disabled:cursor-wait disabled:opacity-60',
  secondary:
    'border border-border bg-card text-primary hover:border-accent hover:bg-muted disabled:cursor-not-allowed disabled:opacity-50',
  ghost: 'text-primary hover:bg-muted disabled:cursor-not-allowed disabled:opacity-50',
  danger:
    'border border-destructive/40 bg-card font-semibold text-destructive-ink hover:bg-destructive hover:text-on-destructive disabled:cursor-not-allowed disabled:opacity-50',
}
</script>

<!-- disabled, onClick, aria-* y class extra llegan como atributos (fallthrough). -->
<template>
  <button
    :type="type"
    :disabled="loading || undefined"
    :aria-busy="loading || undefined"
    :class="['min-h-[44px] cursor-pointer rounded-lg px-4 text-sm transition duration-150 enabled:active:scale-[0.97]', variantClasses[variant]]"
  >
    <span v-if="loading" class="mr-2 inline-block size-3.5 animate-spin rounded-full border-2 border-current border-t-transparent align-[-2px]" aria-hidden="true" />
    <slot />
  </button>
</template>
