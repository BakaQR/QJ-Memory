// Mole 相关函数和类型定义

import { invoke } from "@tauri-apps/api/core"
import { log, logError } from "@renderer/utils/logger"

export interface MoleStatusModel {
  cpu?: MoleStatusCpuModel
  memory?: MoleStatusMemoryModel
}

export interface MoleStatusCpuModel {
  usage?: number
}

export interface MoleStatusMemoryModel {
  used?: number
  total?: number
  used_percent?: number
}

export const getMoleStatus = async () => {
  try {
    const statusRes = await invoke<MoleStatusModel>('get_mole_status')
    log('Mole', statusRes)
    return statusRes
  } catch (error) {
    logError('Mole', error)
    return null
  }
}
