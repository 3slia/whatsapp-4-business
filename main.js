const { app, BrowserWindow, session, ipcMain, shell } = require('electron');
const path = require('path');

const CHROME_UA =
  'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36';

const PARTITIONS = ['persist:wa1', 'persist:wa2', 'persist:wa3', 'persist:wa4'];

function configureWhatsAppSession(partitionName) {
  const ses = session.fromPartition(partitionName);
  ses.setUserAgent(CHROME_UA);

  // Ensure WhatsApp Web receives pure Google Chrome headers (no Electron client-hints)
  ses.webRequest.onBeforeSendHeaders((details, callback) => {
    details.requestHeaders['User-Agent'] = CHROME_UA;
    details.requestHeaders['sec-ch-ua'] =
      '"Google Chrome";v="131", "Chromium";v="131", "Not_A Brand";v="24"';
    details.requestHeaders['sec-ch-ua-mobile'] = '?0';
    details.requestHeaders['sec-ch-ua-platform'] = '"Windows"';
    callback({ requestHeaders: details.requestHeaders });
  });

  // Allow notifications, microphone (voice notes), and clipboard inside WhatsApp
  ses.setPermissionRequestHandler((_webContents, permission, callback) => {
    const allowed = [
      'notifications',
      'media',
      'mediaKeySystem',
      'clipboard-read',
      'clipboard-sanitized-write',
      'fullscreen'
    ];
    callback(allowed.includes(permission));
  });
}

app.on('web-contents-created', (_event, contents) => {
  if (contents.getType() === 'webview') {
    contents.setUserAgent(CHROME_UA);

    // Open external chat links in the user's default browser
    contents.setWindowOpenHandler(({ url }) => {
      if (url && (url.startsWith('https://') || url.startsWith('http://'))) {
        shell.openExternal(url);
      }
      return { action: 'deny' };
    });
  }
});

function createMainWindow() {
  PARTITIONS.forEach(configureWhatsAppSession);

  const win = new BrowserWindow({
    width: 1440,
    height: 900,
    minWidth: 960,
    minHeight: 640,
    title: 'WhatsApp 4 Business — أربع شاشات واتساب بيزنس في نافذة واحدة',
    backgroundColor: '#0b141a',
    autoHideMenuBar: true,
    icon: path.join(__dirname, 'build', 'icon.png'),
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      webviewTag: true,
      spellcheck: true
    }
  });

  win.maximize();
  win.loadFile(path.join(__dirname, 'app', 'index.html'));
}

ipcMain.handle('reset-slot', async (_event, slotNum) => {
  const idx = Number(slotNum);
  if (![1, 2, 3, 4].includes(idx)) return false;
  const ses = session.fromPartition(`persist:wa${idx}`);
  await ses.clearStorageData();
  await ses.clearCache();
  return true;
});

ipcMain.handle('get-chrome-ua', () => CHROME_UA);

app.whenReady().then(() => {
  createMainWindow();

  app.on('activate', () => {
    if (BrowserWindow.getAllWindows().length === 0) createMainWindow();
  });
});

app.on('window-all-closed', () => {
  if (process.platform !== 'darwin') app.quit();
});
