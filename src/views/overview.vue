<template>
  <div class="w-full h-full bg-bgSecond px-3">
    <a-card :bordered="false" class="w-full h-full">
      <div>
        {{ hms.hardwareStatus }}
      </div>
    </a-card>
  </div>
</template>

<script setup lang="ts">
import { useHardwareMonitorStore } from '@renderer/pinia/stores/hardware-monitor-store';
import { onMounted } from 'vue';

const hms = useHardwareMonitorStore()

onMounted(async () => {
})
</script>
