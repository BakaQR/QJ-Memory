export const log = (name: string, ...args: any[]) => {
  console.log(`[${name}]: `, ...args)
}

export const logWarn = (name: string, ...args: any[]) => {
  console.warn(`[${name}]: `, ...args)
}
export const logError = (name: string, ...args: any[]) => {
  console.error(`[${name}]: `, ...args)
}
