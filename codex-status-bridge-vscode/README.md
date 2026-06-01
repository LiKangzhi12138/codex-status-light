# Codex Status Bridge

Codex Status Bridge 是一个本地使用的 VS Code 辅助插件，用于把 VS Code 中的 Codex 工作状态写入本机状态文件，并配合 Windows 桌面状态灯程序显示当前状态。

## 功能说明

插件会在 VS Code 状态栏显示 Codex 当前状态，并把状态写入：

```text
%APPDATA%\CodexStatusLamp\status.json