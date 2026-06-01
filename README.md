# Codex Status Lamp

Codex Status Lamp 是一个用于显示 Codex 工作状态的 Windows 桌面状态灯工具。它通过本机状态文件把 Codex CLI、VS Code 中的 Codex 辅助插件和桌面悬浮灯连接起来，让 Codex 当前是运行中、等待确认、已完成还是空闲能够被直观看到。

状态文件默认位于：

```text
%APPDATA%\CodexStatusLamp\status.json
```

桌面程序会轮询这个文件，并根据其中的 `color` 字段显示红、黄、绿、灰四种状态。

## 功能特性

1. Windows 桌面悬浮状态灯：运行后显示在桌面上方，可作为一个轻量提示窗口常驻。
2. 四种状态颜色：
   - `yellow`：Codex 正在运行。
   - `red`：Codex 需要用户确认。
   - `green`：Codex 运行完成。
   - `gray`：空闲或未连接。
3. 吸附模式：支持吸附到屏幕上方、左侧、右侧。
4. 交通灯形态：吸附后切换为更紧凑的交通灯样式，减少屏幕占用。
5. 双屏支持：窗口位置会按当前屏幕工作区处理，适合多显示器环境。
6. 状态保存：关闭前的位置、大小和吸附状态会保存，下次启动继续使用。
7. 自定义应用图标：WPF 项目使用 `codex-status-lamp-windows/Assets/codex-status-lamp.ico` 作为应用图标。
8. VS Code 辅助插件：可在 VS Code 状态栏显示状态，并手动切换状态。
9. Codex hooks 自动联动：可通过 Codex 生命周期事件自动写入状态文件，实现自动变色。

## 项目结构

当前仓库主要包含以下内容：

```text
codex-status-project/
├─ codex-status-lamp-windows/          # Windows WPF 桌面状态灯程序
│  ├─ Assets/
│  │  └─ codex-status-lamp.ico         # 应用图标，应随源码提交
│  ├─ App.xaml
│  ├─ App.xaml.cs
│  ├─ AssemblyInfo.cs
│  ├─ MainWindow.xaml
│  ├─ MainWindow.xaml.cs
│  └─ codex-status-lamp-windows.csproj
├─ codex-status-bridge-vscode/         # VS Code 状态桥接插件
│  ├─ .vscode/                         # 调试任务配置，settings.json 属于个人配置
│  ├─ src/
│  │  ├─ extension.ts
│  │  └─ test/
│  ├─ package.json
│  ├─ package-lock.json
│  ├─ tsconfig.json
│  ├─ eslint.config.mjs
│  ├─ .vscodeignore
│  └─ .vscode-test.mjs
├─ release/                            # 本地发布目录，不建议提交
└─ backup-*/                           # 本地备份目录，不建议提交
```

`codex-status-lamp-windows/bin`、`codex-status-lamp-windows/obj`、`codex-status-bridge-vscode/out`、`codex-status-bridge-vscode/node_modules`、`*.vsix` 都是构建或安装后生成的内容，不需要提交到 GitHub。

## 运行环境

- Windows 10/11。
- .NET SDK，当前 WPF 项目的 `TargetFramework` 是 `net10.0-windows`。
- Node.js 和 npm。
- VS Code。
- Codex CLI 或 VS Code 中的 Codex 插件。

## Windows 桌面状态灯运行方式

进入 WPF 项目目录：

```powershell
cd codex-status-lamp-windows
dotnet run
```

程序启动后会读取：

```text
%APPDATA%\CodexStatusLamp\status.json
```

如果要发布为独立 exe，可以执行：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

常见发布位置是：

```text
codex-status-lamp-windows\bin\Release\net10.0-windows\win-x64\publish\codex-status-lamp-windows.exe
```

如果你把发布产物复制到仓库根目录下的 `release/CodexStatusLamp/`，它只适合作为本地发布目录，不建议提交到源码仓库。

## VS Code 辅助插件运行和安装方式

进入 VS Code 插件项目目录：

```powershell
cd codex-status-bridge-vscode
npm install
npm run compile
```

开发调试时，在 VS Code 中打开 `codex-status-bridge-vscode` 目录，按 `F5` 启动 Extension Development Host。

打包 VSIX：

```powershell
npx vsce package
```

安装 VSIX：

```powershell
code --install-extension codex-status-bridge-vscode-0.0.1.vsix --force
```

插件提供的命令包括：

- Codex状态灯：选择状态
- Codex状态灯：运行中（黄灯）
- Codex状态灯：需要确认（红灯）
- Codex状态灯：运行完成（绿灯）
- Codex状态灯：空闲/未连接（灰灯）
- Codex状态灯：打开状态文件

这个插件主要用于手动切换状态和调试状态文件；自动联动主要依赖 Codex hooks。

## Codex hooks 自动联动配置

自动联动的基本流程是：

1. Codex hooks 监听 Codex 生命周期事件。
2. hooks 调用本机 PowerShell 脚本。
3. PowerShell 脚本把状态写入 `%APPDATA%\CodexStatusLamp\status.json`。
4. 桌面状态灯轮询 `status.json`，并根据 `color` 字段更新颜色。

hooks 文件通常位于用户本机的 `.codex` 目录中，例如：

```text
C:\Users\你的用户名\.codex\hooks.json
C:\Users\你的用户名\.codex\hooks\codex_status_lamp.ps1
```

请根据自己的 Windows 用户名修改路径。不要直接提交带有个人用户名路径的 hooks 配置。

示例 `hooks.json`：

```json
{
  "hooks": {
    "UserPromptSubmit": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\\Users\\你的用户名\\.codex\\hooks\\codex_status_lamp.ps1 -Status running -Color yellow -Message Codex_running",
            "timeout": 5,
            "statusMessage": "Codex status lamp running"
          }
        ]
      }
    ],
    "PermissionRequest": [
      {
        "matcher": "*",
        "hooks": [
          {
            "type": "command",
            "command": "powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\\Users\\你的用户名\\.codex\\hooks\\codex_status_lamp.ps1 -Status waiting_confirm -Color red -Message Codex_waiting_for_confirmation",
            "timeout": 5,
            "statusMessage": "Codex status lamp waiting"
          }
        ]
      }
    ],
    "PostToolUse": [
      {
        "matcher": "*",
        "hooks": [
          {
            "type": "command",
            "command": "powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\\Users\\你的用户名\\.codex\\hooks\\codex_status_lamp.ps1 -Status running -Color yellow -Message Codex_running_after_tool_use",
            "timeout": 5,
            "statusMessage": "Codex status lamp running after tool use"
          }
        ]
      }
    ],
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\\Users\\你的用户名\\.codex\\hooks\\codex_status_lamp.ps1 -Status done -Color green -Message Codex_done",
            "timeout": 5,
            "statusMessage": "Codex status lamp done"
          }
        ]
      }
    ]
  }
}
```

`codex_status_lamp.ps1` 的作用是接收 `Status`、`Color`、`Message` 等参数，组装 JSON，并写入 `%APPDATA%\CodexStatusLamp\status.json`。这个脚本属于本机 Codex 配置，不在当前仓库内；如果要分享，建议提供不含个人路径的模板。

## 状态文件格式

`status.json` 示例：

```json
{
  "status": "running",
  "color": "yellow",
  "source": "codex-hook",
  "message": "Codex_running",
  "workspace": "codex-status-project",
  "updatedAt": "2026/6/1 12:00:00"
}
```

`color` 字段与桌面状态灯颜色的关系：

| color | 含义 |
| --- | --- |
| `yellow` | Codex 正在运行 |
| `red` | Codex 需要用户确认 |
| `green` | Codex 运行完成 |
| `gray` | 空闲或未连接 |

## 常见问题

### 为什么 VS Code 插件能手动切换，但自动联动不生效？

可能是 Codex hooks 没有被信任，或者 `hooks.json` 路径配置不正确。请先确认 hooks 是否被 Codex 加载，再确认 PowerShell 脚本路径是否存在。

### 为什么 hooks.json 解析失败？

常见原因是 JSON 格式错误、编码错误或 Windows 路径转义错误。在 JSON 字符串里，反斜杠应写成 `\\`。

### 为什么桌面灯没有变化？

检查 `%APPDATA%\CodexStatusLamp\status.json` 是否更新，再检查桌面状态灯程序是否正在运行。如果文件内容已经变化但灯没有变化，可以重启桌面程序确认。

### 为什么打包后图标没有立刻刷新？

这通常是 Windows 图标缓存导致的。可以重启资源管理器，或者重启电脑后再查看。

### 为什么不把 release 目录提交到 GitHub？

`release` 是本地发布产物目录，通常包含 exe、pdb、运行时文件等可重新生成的大文件。源码仓库建议只提交源码、配置、锁文件、图标和说明文档。

## 开发说明

这个项目当前是个人本地工具项目，主要用于提高 Codex 使用过程中的状态感知。它不依赖云端服务，也不会上传状态数据；状态通过本机 `%APPDATA%` 下的 JSON 文件在本机程序之间传递。

## 许可协议

暂未指定。
