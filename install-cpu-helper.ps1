$ErrorActionPreference = "Stop"
$ProjectDir = $PSScriptRoot

$Principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $Principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Relaunching as Administrator to register the PawnIO CPU sensor helper..." -ForegroundColor Yellow
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit 0
}

$ExePath = Get-ChildItem (Join-Path $ProjectDir "bin\Release") -Filter "CGPUTemperatureWidget.exe" -Recurse |
    Where-Object { $_.FullName -like "*\publish\*" } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $ExePath) {
    Write-Host "ERROR: Published CGPUTemperatureWidget.exe not found. Run .\install.ps1 first." -ForegroundColor Red
    exit 1
}

$TaskName = "CG-PU Temperature Sensor Helper"
Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name='CGPUTemperatureWidget.exe'" |
    Where-Object { $_.CommandLine -like '*--sensor-helper*' } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

$Action = New-ScheduledTaskAction -Execute $ExePath -Argument "--sensor-helper"
$Trigger = New-ScheduledTaskTrigger -AtLogOn
$PrincipalTask = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest
$Settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0) -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1)

Register-ScheduledTask -TaskName $TaskName -Action $Action -Trigger $Trigger -Principal $PrincipalTask -Settings $Settings -Force | Out-Null
Start-ScheduledTask -TaskName $TaskName

Write-Host "CPU sensor helper installed and started! CPU temps will now appear in the Dock." -ForegroundColor Green
