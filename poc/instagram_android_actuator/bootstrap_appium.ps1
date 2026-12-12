param(
    [switch]$InstallOnly
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$State = Join-Path $Root ".state"
$NodeRoot = Join-Path $State "node"
$AppiumHome = Join-Path $State "appium-home"
$AppiumBin = Join-Path $NodeRoot "node_modules\.bin\appium.cmd"

New-Item -ItemType Directory -Force -Path $State, $NodeRoot, $AppiumHome | Out-Null

$env:APPIUM_HOME = $AppiumHome

Write-Output "Installing pinned Appium 4.0.1 into local ignored state..."
npm install --prefix $NodeRoot --no-audit --no-fund --save-exact appium@4.0.1

if (-not (Test-Path $AppiumBin)) {
    throw "Pinned Appium binary was not created at $AppiumBin"
}

$priorErrorActionPreference = $ErrorActionPreference
$ErrorActionPreference = "Continue"
$installed = (& $AppiumBin driver list --installed 2>&1 | Out-String)
$listExit = $LASTEXITCODE
$ErrorActionPreference = $priorErrorActionPreference
if ($listExit -ne 0) {
    throw "Appium driver list failed with exit code $listExit"
}
if ($installed -notmatch "uiautomator2") {
    Write-Output "Installing pinned UiAutomator2 driver 10.4.0..."
    & $AppiumBin driver install uiautomator2@10.4.0
} elseif ($installed -notmatch "10\.4\.0") {
    throw "UiAutomator2 is already installed in the isolated APPIUM_HOME but not at pinned version 10.4.0. Remove only '$AppiumHome' and rerun bootstrap."
}

Write-Output "APPIUM_HOME=$AppiumHome"
Write-Output "APPIUM_BIN=$AppiumBin"

if (-not $InstallOnly) {
    Write-Output "Starting Appium on 127.0.0.1:4723"
    & $AppiumBin --address 127.0.0.1 --port 4723
}
