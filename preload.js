const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('waQuadAPI', {
  resetSlot: (slotNum) => ipcRenderer.invoke('reset-slot', slotNum),
  getChromeUA: () => ipcRenderer.invoke('get-chrome-ua')
});
