(function () {
  'use strict';

  const SLOTS = [1, 2, 3, 4];
  let currentMode = 'grid'; // 'grid' | 'slot-1'..'slot-4'
  let gridZoom = parseFloat(localStorage.getItem('wa4_zoom') || '0.75');

  const zoomSelect = document.getElementById('global-zoom');
  zoomSelect.value = String(gridZoom);

  const workspace = document.getElementById('workspace');

  function applyZoomToAll() {
    SLOTS.forEach((n) => {
      const wv = document.getElementById(`wv-${n}`);
      if (!wv || typeof wv.setZoomFactor !== 'function') return;
      try {
        const targetZoom = currentMode === `slot-${n}` ? Math.max(gridZoom, 0.95) : gridZoom;
        wv.setZoomFactor(targetZoom);
      } catch (_err) {
        // Webview may not be dom-ready yet
      }
    });
  }

  function setMode(mode) {
    currentMode = mode;
    document.querySelectorAll('.mode-btn').forEach((btn) => {
      btn.classList.toggle('active', btn.getAttribute('data-mode') === mode);
    });

    if (mode === 'grid') {
      workspace.className = 'workspace layout-grid';
      SLOTS.forEach((n) => {
        document.getElementById(`panel-${n}`).classList.remove('focused');
        const focusBtn = document.querySelector(`.btn-focus[data-slot="${n}"]`);
        if (focusBtn) focusBtn.textContent = '⛶ تكبير';
      });
    } else {
      workspace.className = 'workspace layout-focus';
      SLOTS.forEach((n) => {
        const isTarget = mode === `slot-${n}`;
        document.getElementById(`panel-${n}`).classList.toggle('focused', isTarget);
        const focusBtn = document.querySelector(`.btn-focus[data-slot="${n}"]`);
        if (focusBtn) focusBtn.textContent = isTarget ? '⊞ عرض الـ 4' : '⛶ تكبير';
      });
    }
    applyZoomToAll();
  }

  // Initialize slot names, webview listeners, and unread counters
  SLOTS.forEach((n) => {
    const nameInput = document.getElementById(`name-${n}`);
    const navLabel = document.getElementById(`nav-label-${n}`);
    const savedName = localStorage.getItem(`wa4_name_${n}`);
    if (savedName) {
      nameInput.value = savedName;
      navLabel.textContent = savedName;
    }

    nameInput.addEventListener('input', () => {
      const val = nameInput.value.trim() || `واتساب ${n}`;
      localStorage.setItem(`wa4_name_${n}`, val);
      navLabel.textContent = val;
    });

    const wv = document.getElementById(`wv-${n}`);
    const dot = document.getElementById(`dot-${n}`);
    const badge = document.getElementById(`badge-${n}`);
    const navBadge = document.getElementById(`nav-badge-${n}`);

    wv.addEventListener('dom-ready', () => {
      dot.classList.add('ready');
      try {
        const targetZoom = currentMode === `slot-${n}` ? Math.max(gridZoom, 0.95) : gridZoom;
        wv.setZoomFactor(targetZoom);
        const isMuted = localStorage.getItem(`wa4_mute_${n}`) === '1';
        wv.setAudioMuted(isMuted);
      } catch (_e) {}
    });

    wv.addEventListener('did-start-loading', () => {
      dot.classList.remove('ready');
    });

    wv.addEventListener('did-stop-loading', () => {
      dot.classList.add('ready');
    });

    // Parse unread message count from WhatsApp page title, e.g. "(4) WhatsApp"
    wv.addEventListener('page-title-updated', (e) => {
      const title = e.title || '';
      const match = title.match(/^\((\d+)\)/);
      const count = match ? parseInt(match[1], 10) : 0;
      if (count > 0) {
        badge.textContent = String(count);
        navBadge.textContent = String(count);
        badge.classList.remove('hidden');
        navBadge.classList.remove('hidden');
      } else {
        badge.classList.add('hidden');
        navBadge.classList.add('hidden');
      }
    });
  });

  // Top mode buttons
  document.querySelectorAll('.mode-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      setMode(btn.getAttribute('data-mode'));
    });
  });

  // Zoom selector
  zoomSelect.addEventListener('change', () => {
    gridZoom = parseFloat(zoomSelect.value) || 0.75;
    localStorage.setItem('wa4_zoom', String(gridZoom));
    applyZoomToAll();
  });

  // Reload all
  document.getElementById('btn-reload-all').addEventListener('click', () => {
    SLOTS.forEach((n) => {
      const wv = document.getElementById(`wv-${n}`);
      if (wv) wv.reload();
    });
  });

  // Per-slot Mute
  document.querySelectorAll('.btn-mute').forEach((btn) => {
    const n = btn.getAttribute('data-slot');
    if (localStorage.getItem(`wa4_mute_${n}`) === '1') {
      btn.textContent = '🔕';
    }
    btn.addEventListener('click', () => {
      const wv = document.getElementById(`wv-${n}`);
      const nextMute = localStorage.getItem(`wa4_mute_${n}`) !== '1';
      localStorage.setItem(`wa4_mute_${n}`, nextMute ? '1' : '0');
      btn.textContent = nextMute ? '🔕' : '🔔';
      if (wv && typeof wv.setAudioMuted === 'function') {
        wv.setAudioMuted(nextMute);
      }
    });
  });

  // Per-slot Reload
  document.querySelectorAll('.btn-reload').forEach((btn) => {
    btn.addEventListener('click', () => {
      const n = btn.getAttribute('data-slot');
      const wv = document.getElementById(`wv-${n}`);
      if (wv) wv.reload();
    });
  });

  // Per-slot Focus toggle
  document.querySelectorAll('.btn-focus').forEach((btn) => {
    btn.addEventListener('click', () => {
      const n = btn.getAttribute('data-slot');
      setMode(currentMode === `slot-${n}` ? 'grid' : `slot-${n}`);
    });
  });

  // Per-slot Reset Session (New QR)
  document.querySelectorAll('.btn-reset').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const n = btn.getAttribute('data-slot');
      const slotName = document.getElementById(`name-${n}`).value || `واتساب ${n}`;
      const ok = window.confirm(
        `هل تريد تسجيل الخروج من (${slotName}) ومسح جلسته لإظهار كود QR جديد؟\n(باقي الخطوط الثلاثة لن تتأثر)`
      );
      if (!ok) return;
      if (window.waQuadAPI && window.waQuadAPI.resetSlot) {
        await window.waQuadAPI.resetSlot(Number(n));
      }
      const wv = document.getElementById(`wv-${n}`);
      if (wv) wv.loadURL('https://web.whatsapp.com');
    });
  });
})();
