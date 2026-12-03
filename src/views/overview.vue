<template>
  <div class="w-full h-full bg-bgSecond px-3">
    <a-card :bordered="false" class="w-full h-full">
      <div>
        <Button type="success" text="确定" />
        <div>{{ status?.cpu }}</div>
      </div>
    </a-card>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { getMoleStatus, MoleStatusModel } from '@renderer/utils/mole';
import Button from '@renderer/components/button/Button.vue';

const status = ref<MoleStatusModel | null>()

onMounted(async () => {
  status.value = await getMoleStatus()
})
</script>
