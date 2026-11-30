<template>
  <a-button type="text" class="button p-0! h-8! w-8! flex! justify-center items-center">
    <Icon class="icon" :width="props.size" :height="props.size" :icon="props.icon" />
  </a-button>
</template>

<script setup lang="ts">
import { Icon } from '@iconify/vue'

const props = defineProps({
  icon: {
    type: String,
    default: 'lucide-extended:bird-duotone',
  },
  size: {
    type: String,
    default: '16'
  }
})

</script>
<style scoped lang="scss">
.button {
  .icon{
    transition: all 0.2s ease;
  }

  &:hover {
    .icon {
      transform: scale(1.15);
    }
  }

  &:active {
    .icon {
      transform: scale(0.9);
    }
  }
}
</style>
