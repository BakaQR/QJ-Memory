<template>
  <div class="w-full h-full bg-bgSecond px-3">
    <a-card :bordered="false" class="w-full h-full">
      <div>
        <Button type="success" text="确定" />
      </div>
    </a-card>
  </div>
</template>

<script setup lang="ts">
import { onMounted } from 'vue';
import Button from '@renderer/components/button/Button.vue';

onMounted(async () => {
})
</script>
