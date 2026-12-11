import { log, logError } from "@renderer/utils/logger"
import { invoke } from "@tauri-apps/api/core"
import { listen } from "@tauri-apps/api/event"
import { defineStore } from "pinia"
import { ref } from "vue"

// 启动与存储 LHM 中获取到的系统信息
export const useHardwareMonitorStore = defineStore('hardware-monitor-store', () => {
  const hardwareStatus = ref<string | unknown>('loading')
  const hardwareError = ref()
  const isRunning = ref()

  let listenStatus: (() => void) | undefined
  let listenError: (() => void) | undefined

  const startListen = async () => {
    isRunning.value = true
    listenStatus = await listen('hardware-monitor-status', (event) => {
      hardwareStatus.value = event.payload
      // hardwareStatus.value = JSON.stringify(event.payload, null, 2)
      log('HMS', hardwareStatus.value)
    })

    listenError = await listen('hardware-monitor-error', (event) => {
      hardwareError.value = event.payload
      logError('HMS','错误：', event.payload)
    })

    try {
      await invoke('start_hardware_monitor')
    } catch (error) {
      logError('HMS','启动服务失败：', error)
      cleanListen()
    }
  }

  const cleanListen = () => {
    listenStatus?.()
    listenError?.()
    isRunning.value = false
  }

  return {
    hardwareStatus,
    startListen,
    cleanListen
  }
})
