import { createRouter, createWebHashHistory } from 'vue-router'
import Overview from '@renderer/views/overview.vue'
import Memory from '@renderer/views/memory.vue'
import Clean from '@renderer/views/clean.vue'
import Disk from '@renderer/views/disk.vue'
import Settings from '@renderer/views/settings.vue'

const routes = [
  { path: '/', name: 'Overview', component: Overview },
  { path: '/memory', name: 'Memory', component: Memory },
  { path: '/clean', name: 'Clean', component: Clean },
  { path: '/disk', name: 'Disk', component: Disk },
  { path: '/settings', name: 'Settings', component: Settings },
]

// 路由实例
const router = createRouter({
  history: createWebHashHistory(),
  routes,
})

export{
  router,
  routes
}
