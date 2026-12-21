# Tests PopTranslator inside a Windows VM or PC: sets up Ollama, runs the Core checks, then the speed benchmark.
#   powershell -ExecutionPolicy Bypass -File .\vm-test.ps1              # everything
#   powershell -ExecutionPolicy Bypass -File .\vm-test.ps1 -SkipBench   # setup + checks only
# Results go to .\results next to this script (the folder shared with the Mac).
param([switch]$SkipChecks, [switch]$SkipBench, [string]$Models = 'gemma4:e2b,translategemma:4b')

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$here = $PSScriptRoot
# Ask the CPU, not $env:PROCESSOR_ARCHITECTURE: an emulated x64 shell on Windows on ARM reports AMD64 there.
$arch = if ((Get-CimInstance Win32_Processor | Select-Object -First 1).Architecture -eq 12) { 'arm64' } else { 'amd64' }
$rid = if ($arch -eq 'arm64') { 'win-arm64' } else { 'win-x64' }
$work = Join-Path $env:LOCALAPPDATA 'PopTranslatorTest'
$results = Join-Path $here 'results'
New-Item -ItemType Directory -Force $work, $results | Out-Null

function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }
function Test-Ollama {
    try { Invoke-RestMethod 'http://127.0.0.1:11434/api/version' -TimeoutSec 2 | Out-Null; $true } catch { $false }
}

Step "PC: $arch, CPU $env:NUMBER_OF_PROCESSORS개, RAM $([math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)) GB"

# 1. Ollama: use a running or installed one, otherwise download the portable zip (no installer, no admin).
Step '1/4 Ollama'
$ollama = @(
    (Get-Command ollama -ErrorAction SilentlyContinue | ForEach-Object Source),
    "$env:LOCALAPPDATA\Programs\Ollama\ollama.exe",
    (Get-ChildItem "$env:LOCALAPPDATA\Programs\OllamaZip" -Recurse -Filter ollama.exe -ErrorAction SilentlyContinue | Select-Object -First 1 | ForEach-Object FullName)
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $ollama) {
    $zip = Join-Path $env:TEMP "ollama-windows-$arch.zip"
    Write-Host "Ollama($arch) 내려받는 중… (arm64는 약 0.5 GB)"
    curl.exe -L --fail --progress-bar -o $zip "https://github.com/ollama/ollama/releases/latest/download/ollama-windows-$arch.zip"
    if ($LASTEXITCODE -ne 0) { throw 'Ollama 다운로드 실패' }
    Write-Host '압축 푸는 중…'
    New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\Programs\OllamaZip" | Out-Null
    tar.exe -xf $zip -C "$env:LOCALAPPDATA\Programs\OllamaZip"   # much faster than Expand-Archive
    Remove-Item $zip
    $ollama = Get-ChildItem "$env:LOCALAPPDATA\Programs\OllamaZip" -Recurse -Filter ollama.exe | Select-Object -First 1 | ForEach-Object FullName
}
Write-Host "ollama: $ollama"
if (-not (Test-Ollama)) {
    Start-Process -FilePath $ollama -ArgumentList 'serve' -WindowStyle Hidden
    for ($i = 0; $i -lt 30 -and -not (Test-Ollama); $i++) { Start-Sleep 1 }
    if (-not (Test-Ollama)) { throw 'Ollama 서버가 시작되지 않았어요' }
}
Write-Host "Ollama $((Invoke-RestMethod 'http://127.0.0.1:11434/api/version').version) 실행 중" -ForegroundColor Green

# 2. Models
Step '2/4 모델 내려받기'
foreach ($model in $Models.Split(',')) {
    & $ollama pull $model
    if ($LASTEXITCODE -ne 0) { throw "$model 내려받기 실패" }
}

# 3. Run the tools from a local copy: exes on a network drive trigger security prompts.
$tools = Join-Path $here "tools\$rid"
Copy-Item (Join-Path $tools 'CoreCheck.exe') $work -Force
Copy-Item (Join-Path $here "$rid\PopTranslator.exe") ([Environment]::GetFolderPath('Desktop')) -Force
Get-ChildItem $work, ([Environment]::GetFolderPath('Desktop')) -Filter *.exe | Unblock-File
$check = Join-Path $work 'CoreCheck.exe'

if (-not $SkipChecks) {
    Step '3/4 기능 점검 (언어 감지, 프롬프트, Ollama 연동)'
    & $check | Tee-Object -FilePath (Join-Path $results "checks-$rid.txt")
}

if (-not $SkipBench) {
    Step '4/4 속도·자원 측정 (모델마다 약 3~5분, 쉬는 시간 포함)'
    $local = Join-Path $work "bench-$rid.json"
    & $check --bench --models $Models --out $local
    Copy-Item $local (Join-Path $results "vm-$rid.json") -Force
    Write-Host "`n결과: $(Join-Path $results "vm-$rid.json")" -ForegroundColor Green
}

Write-Host "`n바탕화면에 PopTranslator.exe를 복사해 뒀어요. 더블클릭해서 실행하세요." -ForegroundColor Green
