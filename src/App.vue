<template>
  <a-config-provider
    :locale="localeAntDesignVue"
    :theme="{
      token: {
        colorPrimary: '#2592ff',
        fontSize: 14,
      },
    }">
    <el-config-provider :locale="localeElementPlus">

      <div class="w-screen! h-screen!">
        <a-layout class="w-full! h-full!">
          <a-layout-header data-tauri-drag-region="deep" class="text-primary! bg-bgSecond! p-0! m-0! h-12! flex flex-row items-center">
            <!-- logo 区域 -->
            <div class="h-full ml-2 flex-1">
              <div class="h-full flex flex-row items-center gap-1">
                <img :src="logoUrl" class="size-8"/>
                <div class="font-bold text-base ml-1 text-textPrimary">QJ-Memory</div>
                <IconButton icon="lucide:panel-left" size="16" @click="handleCollapseMenu" />
              </div>
            </div>
            <!-- 菜单栏 -->
              <div class="h-full flex-1 flex flex-row justify-end items-center pr-1">
                <IconButton icon="lucide:minus" size="18" @click="handleMinimize" />
                <IconButton icon="lucide:square" size="14" @click="handleToggleMaximize" />
                <IconButton icon="lucide:x" size="18" @click="handleClose" />
              </div>
          </a-layout-header>
          <a-layout class="flex! flex-row!">
            <a-layout-sider
              theme="light"
              width="38"
              collapsedWidth="0"
              v-model:collapsed="collapsed"
              :trigger="null"
              collapsible
              class="bg-bgSecond!"
              >
              <a-menu
                v-model:selectedKeys="selectedKeys"
                theme="light"
                mode="inline"
                class="bg-bgSecond! border-0!"
                @click="handleMenuClick"
              >
                <a-menu-item v-for="item in menuItems" :key="item.path" class="px-0!">
                  <div class="flex justify-end items-center h-10">
                    <Icon :icon="item.icon" class="inline-block size-5"/>
                  </div>
                </a-menu-item>
              </a-menu>
            </a-layout-sider>
            <a-layout-content>
              <!-- <router-view /> -->
              <div>{{ LHMStatus }}</div>
            </a-layout-content>
          </a-layout>
        </a-layout>
      </div>

    </el-config-provider>
  </a-config-provider>
</template>

<script setup lang="ts">
import { router, routes } from './router'
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import zhCN_AntDesignVue from 'ant-design-vue/es/locale/zh_CN'
import zhCN_ElementPlus from 'element-plus/es/locale/lang/zh-cn'
import logoUrl from '@renderer/assets/icon/logo.svg'
import { getCurrentWindow } from '@tauri-apps/api/window'
import { Icon } from '@iconify/vue'
import { useRoute } from 'vue-router'
import { log, logError } from '@renderer/utils/logger'
import { listen } from '@tauri-apps/api/event'
import { invoke } from '@tauri-apps/api/core'

// 组件语言设置
const localeAntDesignVue = zhCN_AntDesignVue
const localeElementPlus = zhCN_ElementPlus

// 当前路由信息
const route = useRoute()
// 菜单图标 与路由 routes 的顺序对应
const icons = [
  "lucide-extended:layout-dashboard-duotone",
  "lucide-extended:memory-stick-duotone",
  "lucide-extended:broom-sparkles-duotone",
  "lucide-extended:database-search-duotone",
  "lucide-extended:settings-duotone"
]
// 路由路径与图标映射
const menuItems = computed((): {path: string, icon: string}[] => {
  return routes.map((item, index) => {
    return {
      path: item.path,
      icon: icons[index]
    }
  })
})
// 菜单选项 keys  用于路由跳转
const selectedKeys = ref([route.path]);
// 菜单选项点击处理
const handleMenuClick = ({ key }: { key: string }) => {
  // router 是从 ./router 中导出的路由实例
  router.push(key)
}

// 侧边栏收缩
const collapsed = ref<boolean>(false)
// 侧边栏收放
const handleCollapseMenu = () => {
  collapsed.value = !collapsed.value
}

// 最小化
const handleMinimize = () => {
  log('App', '最小化')
  getCurrentWindow().minimize()
}
// 最大化
const handleToggleMaximize = () => {
  log('App', '切换最大化')
  getCurrentWindow().toggleMaximize()
}
// 关闭
const handleClose = () => {
  log('App', '关闭')
  getCurrentWindow().close()
}

let unlistenStatus: (() => void) | undefined
let unlistenError: (() => void) | undefined
const LHMStatus = ref()

onMounted(async () => {
  // 禁止鼠标侧键功能
  window.addEventListener('mouseup', (e) => {
    if (e.button === 3 || e.button === 4) e.preventDefault()
  })

  unlistenStatus = await listen('hardware-monitor-status', (event) => {
    log('LHM','原始快照：', event.payload)
    LHMStatus.value = JSON.stringify(event.payload, null, 2)
  })

  unlistenError = await listen('hardware-monitor-error', (event) => {
    logError('LHM','错误：', event.payload)
  })

  try {
    await invoke('start_hardware_monitor')
  } catch (error) {
    logError('LHM','启动服务失败：', error)
  }
})

onBeforeUnmount(() => {
  unlistenStatus?.()
  unlistenError?.()
})

</script>
<style scoped lang="scss">
@use '_color';

// 菜单选项
:deep(.ant-menu-item) {
  transition: transform 0.2s ease !important;
}

// 菜单选项——选中
:deep(.ant-menu-item-selected) {
  background-color: color.$light-background-second !important;
  color: color.$light-primary !important;
}

// 菜单选项——悬停
:deep(.ant-menu-item:hover) {
  background-color: color.$light-background-second !important;
  color: color.$light-primary-hover !important;
  transform: scale(1.15);
}

// 菜单选项——激活
:deep(.ant-menu-item:active) {
  background-color: color.$light-background-second !important;
  color: color.$light-primary-active !important;
  transform: scale(0.9);
}
</style>
