<template>
  <a-button type="text" class="p-0! h-8! w-8! flex! justify-center items-center">
    <Icon :width="props.size" height="props.size" :icon="props.icon"></Icon>
  </a-button>
</template>

<script setup lang="ts">
import { Icon } from '@iconify/vue'

const props = defineProps({
  icon: {
    type: String,
    default: 'lucide:bot-x',
  },
  size: {
    type: String,
    default: '16'
  }
})

// const emit = defineEmits<{
//   (e: 'update:checked', value: boolean): void
// }>()

</script>
