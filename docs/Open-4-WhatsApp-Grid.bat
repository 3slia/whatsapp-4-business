@echo off
title WhatsApp 4 Business - Auto 2x2 Grid Launcher
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "Add-Type -AssemblyName System.Windows.Forms; ^
   $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea; ^
   $w = [int]($area.Width / 2); ^
   $h = [int]($area.Height / 2); ^
   $x0 = $area.Left; $y0 = $area.Top; ^
   $x1 = $x0 + $w;   $y1 = $y0 + $h; ^
   $candidates = @( ^
     \"$env:ProgramFiles\Google\Chrome\Application\chrome.exe\", ^
     \"${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe\", ^
     \"$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe\", ^
     \"${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe\", ^
     \"$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe\" ^
   ); ^
   $browser = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1; ^
   if (-not $browser) { Write-Host 'Chrome or Edge not found!' -ForegroundColor Red; pause; exit 1 }; ^
   $coords = @(@($x0,$y0), @($x1,$y0), @($x0,$y1), @($x1,$y1)); ^
   for ($i = 0; $i -lt 4; $i++) { ^
     $slot = $i + 1; ^
     $dir = Join-Path $env:LOCALAPPDATA \"WhatsApp4Business_Profiles\Slot_$slot\"; ^
     New-Item -ItemType Directory -Force -Path $dir | Out-Null; ^
     $px = $coords[$i][0]; $py = $coords[$i][1]; ^
     Start-Process -FilePath $browser -ArgumentList \"--user-data-dir=`\"$dir`\"\",\"--app=https://web.whatsapp.com\",\"--window-position=$px,$py\",\"--window-size=$w,$h\",\"--no-first-run\"; ^
     Start-Sleep -Milliseconds 500; ^
   }"
exit
