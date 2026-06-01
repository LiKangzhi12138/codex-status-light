import * as vscode from 'vscode';
import * as fs from 'fs';
import * as path from 'path';
import * as os from 'os';

type LampColor = 'red' | 'yellow' | 'green' | 'gray';

interface LampStatusPayload {
    status: string;
    color: LampColor;
    source: string;
    message: string;
    workspace: string;
    updatedAt: string;
}

let statusBarItem: vscode.StatusBarItem;
let currentColor: LampColor = 'green';
let currentMessage = 'VS Code 已连接';

export function activate(context: vscode.ExtensionContext) {
    statusBarItem = vscode.window.createStatusBarItem(
        vscode.StatusBarAlignment.Right,
        100
    );

    statusBarItem.command = 'codexStatusLamp.pickStatus';
    statusBarItem.tooltip = '点击切换 Codex 状态灯';
    statusBarItem.show();

    context.subscriptions.push(statusBarItem);

    context.subscriptions.push(
        vscode.commands.registerCommand('codexStatusLamp.pickStatus', pickStatus),
        vscode.commands.registerCommand('codexStatusLamp.markRunning', () => {
            markStatus('running', 'yellow', 'Codex 正在运行');
        }),
        vscode.commands.registerCommand('codexStatusLamp.markWaiting', () => {
            markStatus('waiting_confirm', 'red', 'Codex 需要你确认');
        }),
        vscode.commands.registerCommand('codexStatusLamp.markDone', () => {
            markStatus('done', 'green', 'Codex 运行完成');
        }),
        vscode.commands.registerCommand('codexStatusLamp.markIdle', () => {
            markStatus('idle', 'gray', 'Codex 当前空闲');
        }),
        vscode.commands.registerCommand('codexStatusLamp.openStatusFile', openStatusFile),
        vscode.workspace.onDidChangeWorkspaceFolders(() => {
            markStatus(getStatusNameByColor(currentColor), currentColor, currentMessage, false);
        })
    );

    markStatus('connected', 'green', 'VS Code 已连接到桌面状态灯', false);
}

export function deactivate() {
    try {
        writeStatusFile({
            status: 'vscode_closed',
            color: 'gray',
            source: 'vscode-extension',
            message: 'VS Code 辅助插件已关闭',
            workspace: getWorkspaceName(),
            updatedAt: getNowText()
        });
    } catch {
        // 关闭阶段失败不影响 VS Code 正常退出。
    }
}

async function pickStatus() {
    const picked = await vscode.window.showQuickPick(
        [
            {
                label: '$(sync~spin) 运行中',
                description: '黄灯',
                color: 'yellow' as LampColor,
                status: 'running',
                message: 'Codex 正在运行'
            },
            {
                label: '$(warning) 需要确认',
                description: '红灯',
                color: 'red' as LampColor,
                status: 'waiting_confirm',
                message: 'Codex 需要你确认'
            },
            {
                label: '$(pass-filled) 运行完成',
                description: '绿灯',
                color: 'green' as LampColor,
                status: 'done',
                message: 'Codex 运行完成'
            },
            {
                label: '$(circle-large-outline) 空闲/未连接',
                description: '灰灯',
                color: 'gray' as LampColor,
                status: 'idle',
                message: 'Codex 当前空闲'
            }
        ],
        {
            placeHolder: '选择要显示到 Windows 桌面状态灯上的 Codex 状态'
        }
    );

    if (!picked) {
        return;
    }

    markStatus(picked.status, picked.color, picked.message);
}

function markStatus(
    status: string,
    color: LampColor,
    message: string,
    showNotification = true
) {
    currentColor = color;
    currentMessage = message;

    const payload: LampStatusPayload = {
        status,
        color,
        source: 'vscode-extension',
        message,
        workspace: getWorkspaceName(),
        updatedAt: getNowText()
    };

    writeStatusFile(payload);
    updateStatusBar(color, message);

    if (showNotification) {
        vscode.window.setStatusBarMessage(`Codex状态灯：${message}`, 1800);
    }
}

function writeStatusFile(payload: LampStatusPayload) {
    const statusFilePath = getStatusFilePath();
    const statusDir = path.dirname(statusFilePath);

    if (!fs.existsSync(statusDir)) {
        fs.mkdirSync(statusDir, { recursive: true });
    }

    const tempFilePath = `${statusFilePath}.tmp`;

    fs.writeFileSync(
        tempFilePath,
        JSON.stringify(payload, null, 2),
        'utf8'
    );

    fs.renameSync(tempFilePath, statusFilePath);
}

function updateStatusBar(color: LampColor, message: string) {
    if (!statusBarItem) {
        return;
    }

    if (color === 'red') {
        statusBarItem.text = '$(error) Codex：需要确认';
        statusBarItem.backgroundColor = new vscode.ThemeColor('statusBarItem.errorBackground');
    } else if (color === 'yellow') {
        statusBarItem.text = '$(sync~spin) Codex：运行中';
        statusBarItem.backgroundColor = new vscode.ThemeColor('statusBarItem.warningBackground');
    } else if (color === 'green') {
        statusBarItem.text = '$(pass-filled) Codex：完成';
        statusBarItem.backgroundColor = undefined;
    } else {
        statusBarItem.text = '$(circle-large-outline) Codex：空闲';
        statusBarItem.backgroundColor = undefined;
    }

    statusBarItem.tooltip = `Codex状态灯：${message}\n点击可切换状态`;
}

async function openStatusFile() {
    const statusFilePath = getStatusFilePath();

    if (!fs.existsSync(statusFilePath)) {
        markStatus('connected', 'green', 'VS Code 已连接到桌面状态灯', false);
    }

    const document = await vscode.workspace.openTextDocument(statusFilePath);
    await vscode.window.showTextDocument(document);
}

function getStatusFilePath(): string {
    const appData = process.env.APPDATA;

    if (appData && appData.trim().length > 0) {
        return path.join(appData, 'CodexStatusLamp', 'status.json');
    }

    return path.join(
        os.homedir(),
        'AppData',
        'Roaming',
        'CodexStatusLamp',
        'status.json'
    );
}

function getWorkspaceName(): string {
    if (vscode.workspace.name && vscode.workspace.name.trim().length > 0) {
        return vscode.workspace.name;
    }

    const firstFolder = vscode.workspace.workspaceFolders?.[0];

    if (firstFolder) {
        return path.basename(firstFolder.uri.fsPath);
    }

    return '未打开工作区';
}

function getNowText(): string {
    return new Date().toLocaleString('zh-CN', {
        hour12: false
    });
}

function getStatusNameByColor(color: LampColor): string {
    if (color === 'red') {
        return 'waiting_confirm';
    }

    if (color === 'yellow') {
        return 'running';
    }

    if (color === 'green') {
        return 'done';
    }

    return 'idle';
}