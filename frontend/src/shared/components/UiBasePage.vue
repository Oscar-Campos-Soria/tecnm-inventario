<script setup lang="ts">
// Raíz del contenido de cada página dentro del layout. fluid (por defecto) usa todo el ancho
// de <main>; fluid=false centra el contenido con un ancho máximo (--page-max-width).
withDefaults(defineProps<{ fluid?: boolean }>(), { fluid: true })
</script>

<template>
  <div class="base-page" :class="{ 'base-page--centered': !fluid }">
    <slot />
  </div>
</template>

<style scoped>
.base-page {
  width: 100%;
  min-width: 0;
}
.base-page--centered {
  max-width: var(--page-max-width, 60rem);
  margin-inline: auto;
}
</style>
