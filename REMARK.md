## 图标

### 安装图标集

在 [Iconify](https://icon-sets.iconify.design/) 中寻找到对应图标集，名字转为小写和使用短横线连接，就是对应的安装包名

Lucide Extended -> lucide-extended

```
pnpm add -D @iconify-json/lucide-extended
```

### 使用图标

```vue
import { Icon } from '@iconify/vue'

<Icon width="32" height="32" icon="lucide-extended:bird-duotone" />
```



## 样式

### View 页面组件

页面内使用 px-3 (12px) 内边距



## 辅助程序

### HardwareMonitor 构建

使用命令行直接构建输出到 ./src-tauri/resources/hardware-monitor

```
& 'C:\Program Files\dotnet\dotnet.exe' publish `
  .\src-hardware-monitor\QjMemory.HardwareMonitor.csproj `
  -c Release `
  -o .\src-tauri\resources\hardware-monitor
```


