<script setup lang="ts">
// Tecsito, robot pixelado (cuadrícula de 12x12). Cabeza en currentColor y ojos/boca con el color de la tarjeta:
// se ve igual en tema claro y oscuro. mode: idle = parpadea; typing = se mueve y la antena late; still = sin animación.
withDefaults(defineProps<{ mode?: 'idle' | 'typing' | 'still' }>(), { mode: 'idle' })
</script>

<template>
  <svg viewBox="0 0 12 12" shape-rendering="crispEdges" aria-hidden="true" :class="['tecsito', `tecsito--${mode}`]">
    <!-- antena -->
    <rect class="tecsito-antenna fill-accent" x="5" y="0" width="2" height="1" />
    <rect x="5" y="1" width="2" height="1" fill="currentColor" />
    <!-- orejas -->
    <rect x="0" y="4" width="1" height="3" fill="currentColor" />
    <rect x="11" y="4" width="1" height="3" fill="currentColor" />
    <!-- cabeza -->
    <rect x="1" y="2" width="10" height="7" fill="currentColor" />
    <!-- ojos y boca -->
    <rect class="tecsito-eye fill-card" x="3" y="4" width="2" height="2" />
    <rect class="tecsito-eye fill-card" x="7" y="4" width="2" height="2" />
    <rect class="fill-card" x="4" y="7" width="4" height="1" />
    <!-- cuerpo y pies -->
    <rect x="2" y="9" width="8" height="2" fill="currentColor" />
    <rect x="3" y="11" width="2" height="1" fill="currentColor" />
    <rect x="7" y="11" width="2" height="1" fill="currentColor" />
  </svg>
</template>

<style scoped>
.tecsito-eye {
  transform-box: fill-box;
  transform-origin: center;
}

@media (prefers-reduced-motion: no-preference) {
  .tecsito--idle .tecsito-eye {
    animation: tecsito-blink 5s infinite;
  }
  .tecsito--typing {
    animation: tecsito-bob 0.7s ease-in-out infinite;
  }
  .tecsito--typing .tecsito-antenna {
    animation: tecsito-ping 0.7s steps(2) infinite;
  }
}

@keyframes tecsito-blink {
  0%,
  92%,
  100% {
    transform: scaleY(1);
  }
  95% {
    transform: scaleY(0.1);
  }
}

@keyframes tecsito-bob {
  50% {
    transform: translateY(-8%) rotate(-4deg);
  }
}

@keyframes tecsito-ping {
  50% {
    opacity: 0.2;
  }
}
</style>
