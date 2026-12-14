$ErrorActionPreference = "Stop"

$ProjectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$DashboardDir = Join-Path $ProjectDir "dashboard_hxtend_v2"

if (-not (Test-Path $DashboardDir)) {
  Write-Host "Dashboard folder not found: $DashboardDir" -ForegroundColor Red
  Read-Host "Press Enter to exit"
  exit 1
}

Set-Location $DashboardDir

$NpmCommandInfo = Get-Command npm.cmd -ErrorAction SilentlyContinue
if (-not $NpmCommandInfo) {
  $NpmCommandInfo = Get-Command npm -ErrorAction SilentlyContinue
}
if (-not $NpmCommandInfo) {
  Write-Host "Node.js/npm was not found. Install Node.js LTS and run this launcher again." -ForegroundColor Red
  Read-Host "Press Enter to exit"
  exit 1
}
$NpmCommand = $NpmCommandInfo.Source

$Port = if ($env:PORT) { $env:PORT } else { "3000" }

$LanIp = "127.0.0.1"
try {
  $ConfiguredLanIp = [string]$env:HXTEND_LAN_IP
  if ($ConfiguredLanIp -match "^(25[0-5]|2[0-4]\d|1?\d?\d)(\.(25[0-5]|2[0-4]\d|1?\d?\d)){3}$") {
    $LanIp = $ConfiguredLanIp
  } else {
    # Prefer a real LAN adapter with a default gateway. VirtualBox/Hyper-V
    # host-only adapters are up too, but normally have no gateway (for
    # example 192.168.56.1) and must not be advertised to the glasses.
    $CandidateIp = Get-NetIPConfiguration |
      Where-Object { $_.IPv4Address -and $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq "Up" } |
      ForEach-Object { $_.IPv4Address.IPAddress } |
      Where-Object { $_ -and $_ -notlike "169.254.*" -and $_ -ne "127.0.0.1" } |
      Select-Object -First 1

    if (-not $CandidateIp) {
      $CandidateIp = Get-NetIPConfiguration |
        Where-Object { $_.IPv4Address -and $_.NetAdapter.Status -eq "Up" } |
        ForEach-Object { $_.IPv4Address.IPAddress } |
        Where-Object { $_ -and $_ -notlike "169.254.*" -and $_ -ne "127.0.0.1" } |
        Select-Object -First 1
    }

    if ($CandidateIp) {
      $LanIp = $CandidateIp
    }
  }
} catch {
  Write-Host "Could not auto-detect LAN IP. Using 127.0.0.1." -ForegroundColor Yellow
}

$env:HOST = "0.0.0.0"
$env:PORT = $Port
$env:HTTPS = "0"
$env:NEXT_PUBLIC_HTTPS = ""
$env:NEXT_PUBLIC_SSL = ""
$env:SSL_CRT_FILE = ""
$env:SSL_KEY_FILE = ""
$env:HXTEND_STREAM_HOST = $LanIp
$env:NEXT_PUBLIC_HXTEND_STREAM_HOST = $LanIp
$env:HXTEND_SERVER_HOST = $LanIp
$env:NEXT_PUBLIC_DASHBOARD_PROTOCOL = "http"
$env:NEXT_DIST_DIR = ".next-dev"

# Windows/NVIDIA low-latency RTSP profile. The relay creates one shared
# FFmpeg process per configured source (up to ten) and encodes H.264 with
# CUDA/NVENC before publishing native RTSP H.264. The HTTP MJPEG relay remains
# available only for the Unity Editor compatibility view; Android/XREAL uses
# the native RTSP H.264 path below and never decodes MJPEG.
$env:HXTEND_RTSP_MAX_MONITORS = "10"
$env:HXTEND_RTSP_OUTPUT_FORMAT = "mp4"
$env:HXTEND_RTSP_HWACCEL = "cuda"
$env:HXTEND_RTSP_GPU = "0"
$env:HXTEND_RTSP_SERVER_HOST = $LanIp
$env:HXTEND_RTSP_SERVER_PORT = "8554"
$env:HXTEND_RTSP_PUBLISH_TRANSPORT = "tcp"
$env:HXTEND_RTSP_RELAY_WIDTH = "854"
$env:HXTEND_RTSP_RELAY_FPS = "24"
$env:HXTEND_RTSP_RELAY_BITRATE = "1.5M"
$env:HXTEND_RTSP_EXTRA_WIDTH = "640"
$env:HXTEND_RTSP_EXTRA_FPS = "20"
$env:HXTEND_RTSP_EXTRA_BITRATE = "900k"
$env:HXTEND_HTTP_RTSP_WIDTH = "960"
$env:HXTEND_HTTP_RTSP_FPS = "25"
$env:HXTEND_HTTP_RTSP_BITRATE = "1.5M"

$LocalFfmpeg = Join-Path $ProjectDir "tools\ffmpeg\bin\ffmpeg.exe"
$ConfiguredFfmpeg = $env:HXTEND_FFMPEG_PATH
if ($ConfiguredFfmpeg -and (Test-Path -LiteralPath $ConfiguredFfmpeg)) {
  $FfmpegCommand = $ConfiguredFfmpeg
} elseif (Test-Path $LocalFfmpeg) {
  $env:HXTEND_FFMPEG_PATH = $LocalFfmpeg
  $FfmpegCommand = $LocalFfmpeg
} else {
  $FfmpegCommand = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
  if ($FfmpegCommand) {
    $env:HXTEND_FFMPEG_PATH = $FfmpegCommand
  }
  if (-not $FfmpegCommand) {
    Write-Host ""
    Write-Host "[Warning] FFmpeg was not found in PATH." -ForegroundColor Yellow
    Write-Host "RTSP monitor relay needs FFmpeg. Install it or set HXTEND_FFMPEG_PATH."
    Write-Host "Example: setx HXTEND_FFMPEG_PATH C:\ffmpeg\bin\ffmpeg.exe"
    Write-Host ""
  }
}

if ($FfmpegCommand) {
  $Nvenc = & $FfmpegCommand -hide_banner -encoders 2>$null |
    Select-String -Pattern "h264_nvenc" -Quiet
  if (-not $Nvenc) {
    Write-Host "[Warning] FFmpeg does not expose h264_nvenc; relay will fall back to libx264." -ForegroundColor Yellow
  }
}

$NvidiaSmi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if (-not $NvidiaSmi) {
  Write-Host "[Warning] nvidia-smi was not found. Install/update the NVIDIA driver for CUDA/NVENC." -ForegroundColor Yellow
} else {
  Write-Host "NVIDIA GPU:" -ForegroundColor DarkCyan
  & $NvidiaSmi.Source --query-gpu=name,driver_version --format=csv,noheader 2>$null
}

Write-Host "Starting Hxtend dashboard for Windows" -ForegroundColor Cyan
Write-Host "Local:   http://localhost:$Port/dashboard"
Write-Host "Network: http://$LanIp`:$Port/dashboard"
Write-Host "Viewer:  http://$LanIp`:$Port/HxtendViewer"
Write-Host "RTSP relay endpoint: http://$LanIp`:$Port/api/hxtend/rtsp-relay"
Write-Host "RTSP H.264 output: rtsp://$LanIp`:8554/monitor-1 .. monitor-10"
Write-Host "Protocol forced to HTTP to avoid browser certificate warnings."
Write-Host ""

# A previous cmd window can leave start-dashboard-dev.js alive after its
# children were terminated. Stop only the known Hxtend launcher tree first so
# it cannot reclaim a port while this launcher is starting.
$HxtendLauncherPattern = "start-dashboard-dev\.js|start-rtsp-publishers\.js|mediamtx(?:\.exe)?|realtime-server[\\/]server\.js|node_modules[\\/]peer[\\/]dist[\\/]bin[\\/]peerjs\.js"
try {
  $PreviousHxtendProcesses = Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
    Where-Object {
      $_.ProcessId -ne $PID -and
      $_.CommandLine -and
      $_.CommandLine -match $HxtendLauncherPattern -and
      $_.Name -in @("node.exe", "cmd.exe", "npm.cmd", "npm.exe")
    }

  foreach ($PreviousProcess in $PreviousHxtendProcesses) {
    Stop-Process -Id $PreviousProcess.ProcessId -Force -ErrorAction SilentlyContinue
  }
  if ($PreviousHxtendProcesses) {
    Start-Sleep -Milliseconds 700
  }
} catch {
  Write-Host "Could not clean a previous Hxtend launcher. Continuing..." -ForegroundColor Yellow
}

foreach ($ListenPort in @([int]$Port, 8000, 8848, 9001, 8554, 10000, 10001)) {
  try {
    Get-NetTCPConnection -LocalPort $ListenPort -State Listen -ErrorAction SilentlyContinue |
      Select-Object -ExpandProperty OwningProcess -Unique |
      ForEach-Object {
        if ($_ -and $_ -ne $PID) {
          Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue
        }
      }
  } catch {
    Write-Host "Could not clear port $ListenPort. Continuing..." -ForegroundColor Yellow
  }
}

$NextWindowsLauncher = Join-Path $DashboardDir "node_modules\.bin\next.cmd"
if (-not (Test-Path "node_modules") -or -not (Test-Path $NextWindowsLauncher)) {
  Write-Host "Installing dashboard dependencies..."
  & $NpmCommand install
  if ($LASTEXITCODE -ne 0) {
    Write-Host "npm install failed." -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit $LASTEXITCODE
  }
}

Start-Process "http://$($LanIp):$Port/dashboard?protocol=http&secure=false"

& $NpmCommand run dev

Read-Host "Dashboard stopped. Press Enter to exit"
