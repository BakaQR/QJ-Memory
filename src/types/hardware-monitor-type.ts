export interface HardwareMonitorStatusType {
  // 抓取时间
  capturedAt: string
  // 硬件信息
  hardware: string
  // PawnIo安装信息
  pawnIo: HardwareMonitorStatusPawnIoType
  // 版本?
  schemaVersion: number
}

export interface HardwareMonitorStatusHardwareType {
  // 硬件id，通过 / 路径拼接显示具体硬件：/memory/dimm/0 第一根插槽的内存
  id: string
  // 硬件名称
  name: string
  // 传感器信息
  // 树状节点最底层，有 subHardware 的情况下这里会是空值
  sensors: HardwareMonitorStatusHardwareSensorsType[]
  // 子节点硬件信息，会包含 HardwareMonitorStatusHardwareType 直到没有子项
  subHardware: HardwareMonitorStatusHardwareType[]
  type: string
}

// 传感器信息
export interface HardwareMonitorStatusHardwareSensorsType {
  name: string
  type: string
  value: number
}

// PawnIo安装信息
export interface HardwareMonitorStatusPawnIoType {
  installed: boolean
  version: string
}
