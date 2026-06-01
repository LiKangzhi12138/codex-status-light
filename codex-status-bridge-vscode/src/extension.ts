import * as vscode from 'vscode';
import * as fs from 'fs';
import * as path from 'path';
import * as os from 'os';

type LampColor = 'red' | 'yellow' | 'green' | 'gray';

let statusBarItem: vscode.StatusBarItem | undefined;

export function activate(context: vscode.ExtensionContext) {
    console.log('Codex Status Bridge activated.');

    statusBarItem = vscode.window.createStatusBarItem(
        vscode.StatusBarAlignment.Right,
        100
    );

    statusBarItem.command = 'codexStatusLamp.pickStatus';
    statusBarItem.tooltip = '点击切换 Codex 桌面状态灯';
    statusBarItem.text = '$(pass-filled) Codex：完成';
    statusBarItem.show();

    context.subscriptions.push(statusBarItem);

    context.subscriptions.push(
        vscode.commands.registerCommand('codexStatusLamp.pickStatus', pickStatus),
        vscode.commands.registerCommand('codexStatusLamp.markRunning', () => setLampStatus('running', 'yellow', 'Codex 正在运行')),
        vscode.commands.registerCommand('codexStatusLamp.markWaiting', () => setLampStatus('waiting_confirm', 'red', 'Codex 需要你确认')),
        vscode.commands.registerCommand('codexStatusLamp.markDone', () => setLampStatus('done', 'green', 'Codex 运行完成')),
        vscode.commands.registerCommand('codexStatusLamp.markIdle', () => setLampStatus('idle', 'gray', 'Codex 当前空闲')),
        vscode.commands.registerCommand('codexStatusLamp.openStatusFile', openStatusFile)
    );

    setLampStatus(
        'connected',
        'green',
        'VS Code 状态灯桥接插件已启动',
        false
    );

    vscode.window.showInformationMessage('Codex Status Bridge 已启动');
}

export function deactivate() {
    try {
        writeStatusFile({
            status: 'vscode_closed',
            color: 'gray',
            source: 'vscode-extension',
            message: 'VS Code 状态灯桥接插件已关闭',
            workspace: getWorkspaceName(),
            updatedAt: getNowText()
        });
    } catch {
    }
}

async function pickStatus() {
    const picked = await vscode.window.showQuickPick(
        [
            {
                label: '运行中',
                description: '黄灯',
                status: 'running',
                color: 'yellow' as LampColor,
                message: 'Codex 正在运行'
            },
            {
                label: '需要确认',
                description: '红灯',
                status: 'waiting_confirm',
                color: 'red' as LampColor,
                message: 'Codex 需要你确认'
            },
            {
                label: '运行完成',
                description: '绿灯',
                status: 'done',
                color: 'green' as LampColor,
                message: 'Codex 运行完成'
            },
            {
                label: '空闲/未连接',
                description: '灰灯',
                status: 'idle',
                color: 'gray' as LampColor,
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

    setLampStatus(picked.status, picked.color, picked.message);
}

function setLampStatus(
    status: string,
    color: LampColor,
    message: string,
    showMessage = true
) {
    writeStatusFile({
        status,
        color,
        source: 'vscode-extension',
        message,
        workspace: getWorkspaceName(),
        updatedAt: getNowText()
    });

    updateStatusBar(color, message);

    if (showMessage) {
        vscode.window.setStatusBarMessage(`Codex状态灯：${message}`, 1800);
    }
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

    statusBarItem.tooltip = `Codex状态灯：${message}`;
}

function writeStatusFile(payload: {
    status: string;
    color: LampColor;
    source: string;
    message: string;
    workspace: string;
    updatedAt: string;
}) {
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

async function openStatusFile() {
    const statusFilePath = getStatusFilePath();

    if (!fs.existsSync(statusFilePath)) {
        setLampStatus(
            'connected',
            'green',
            'VS Code 状态灯桥接插件已启动',
            false
        );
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