<template>
  <a-config-provider
    :locale="localeAntDesignVue"
    :theme="{
      token: {
        colorPrimary: '#2592ff',
        fontSize: 14,
      },
    }"
  >
    <el-config-provider :locale="localeElementPlus">

      <div class="w-screen! h-screen!">
        <a-layout class="w-full! h-full!">
          <a-layout-header data-tauri-drag-region="deep" class="text-gray-900! bg-bgSecond! p-0! m-0! h-10! flex flex-row items-center">
            <!-- logo 区域 -->
            <div class="h-full gap-2 ml-1 flex-1">
              <div class="h-full flex flex-row items-center gap-2">
                <img :src="logoUrl" class="size-8"/>
                <div class="font-bold text-base">QJ-Memory</div>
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
              width="50"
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
              >
                <a-menu-item key="1" class="px-0!">
                  <div class="flex justify-center items-center h-10">
                    <Icon icon="lucide-extended:layout-dashboard-duotone" class="inline-block size-5"/>
                  </div>
                </a-menu-item>
                <a-menu-item key="2" class="px-0!">
                  <div class="flex justify-center items-center h-full">
                    <Icon icon="lucide-extended:bird-duotone" class="inline-block size-5"/>
                  </div>
                </a-menu-item>
                <a-menu-item key="3" class="px-0!">
                  <div class="flex justify-center items-center h-full">
                    <Icon icon="lucide-extended:bird-duotone" class="inline-block size-5"/>
                  </div>
                </a-menu-item>
              </a-menu>
            </a-layout-sider>
            <a-layout-content>
              Content
            </a-layout-content>
          </a-layout>
        </a-layout>
        <a-layout>

          <a-layout>
            <!-- router view -->
            <!-- <router-view /> -->
            <!-- router view -->
          </a-layout>
        </a-layout>
      </div>

    </el-config-provider>
  </a-config-provider>
</template>

<script setup lang="ts">
import router from './router'
import { computed, h, onMounted, reactive, ref } from 'vue'
import zhCN_AntDesignVue from 'ant-design-vue/es/locale/zh_CN'
import zhCN_ElementPlus from 'element-plus/es/locale/lang/zh-cn'
import { useSettingsStore } from '@renderer/pinia/stores/setting-store'
import { BookOutlined, SettingOutlined } from '@ant-design/icons-vue'
import logoUrl from '@renderer/assets/icon/logo.svg'
import { getCurrentWindow } from '@tauri-apps/api/window'
import { Icon } from '@iconify/vue'

const localeAntDesignVue = zhCN_AntDesignVue
const localeElementPlus = zhCN_ElementPlus

const collapsed = ref<boolean>(false)
const selectedKeys = ref<string[]>(['/'])

const storeSettings = useSettingsStore()

const pageNoteCardTitle = computed(() =>
  storeSettings.options.iconTooltip ? '便签' : ''
)
const pageSettingsTitle = computed(() =>
  storeSettings.options.iconTooltip ? '设置' : ''
)

const items = reactive([
  {
    key: '/',
    icon: () => h(BookOutlined, { class: 'text-4xl' }),
    label: '便签',
    title: pageNoteCardTitle,
  },
  {
    key: '/settings',
    icon: () => h(SettingOutlined),
    label: '设置',
    title: pageSettingsTitle,
  },
])

// 路由跳转
const handleMenuRouterTo = ({ key }: { key: string }) => {
  router.push({ path: key })
}

const handleCollapseMenu = () => {
  collapsed.value = !collapsed.value
}

const handleMinimize = () => {
  consoleLog('最小化')
  getCurrentWindow().minimize()
}

const handleToggleMaximize = () => {
  consoleLog('切换最大化')
  getCurrentWindow().toggleMaximize()
}

const handleClose = () => {
  consoleLog('关闭')
  getCurrentWindow().close()
}

onMounted(async () => {
  window.addEventListener('mouseup', (e) => {
    if (e.button === 3 || e.button === 4) e.preventDefault()
  })
})

// 控制台输出
const consoleLog = (msg: any) => {
  const name = 'App'
  console.log(`[${name}]: ${msg}`)
}
</script>
<style scoped lang="scss">
@use '_color';

// 菜单选项
:deep(.ant-menu-item) {
  transition: transform 0.2s ease !important;
}

// 菜单选项——被选中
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
