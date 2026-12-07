param([switch]$Test, [string]$OutputDirectory = 'dist', [switch]$MaterialPreview, [switch]$WallpaperBlurPreview, [switch]$SettingsMorphPreview)
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
if ($WallpaperBlurPreview) { $MaterialPreview = $true }
if ($MaterialPreview) {
    if ($PSBoundParameters.ContainsKey('OutputDirectory') -or $Test) {
        throw 'The material preview has a dedicated output folder and test command.'
    }
    $OutputDirectory = if ($WallpaperBlurPreview) { 'ui-preview\materials\wallpaper-blur-check' } else { 'ui-preview\materials\frosted-theme' }
}
if ($SettingsMorphPreview) {
    if ($MaterialPreview -or $Test -or $PSBoundParameters.ContainsKey('OutputDirectory')) {
        throw 'The settings animation preview has a dedicated output folder and test command.'
    }
    $OutputDirectory = 'ui-preview\settings-morph\app'
}
$taskFramework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$taskCompiler = Join-Path $taskFramework 'csc.exe'
if (-not (Test-Path -LiteralPath $taskCompiler)) { throw '.NET Framework 4.8 C# compiler was not found.' }
$taskOutput = Join-Path $taskRoot $OutputDirectory
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null
$taskAppIconName = (-join @(0x5F85,0x529E,0x8F6F,0x4EF6,0x56FE,0x6807 | ForEach-Object { [char]$_ })) + '.ico'
$taskInternalIconDirectory = (-join @(0x56FE,0x6807 | ForEach-Object { [char]$_ }))
$taskInternalIconName = (-join @(0x5F85,0x529E,0x8F6F,0x4EF6,0x5185,0x56FE,0x6807 | ForEach-Object { [char]$_ })) + '.png'
$taskIcon = Join-Path (Join-Path $taskRoot $taskInternalIconDirectory) $taskAppIconName
$taskInternalIcon = Join-Path (Join-Path $taskRoot $taskInternalIconDirectory) $taskInternalIconName
$taskFloatingIconName = (-join @(0x5F85,0x529E,0x8F6F,0x4EF6,0x56FE,0x6807,0x002D,0x900F,0x660E | ForEach-Object { [char]$_ })) + '.png'
$taskFloatingIcon = Join-Path (Join-Path $taskRoot $taskInternalIconDirectory) $taskFloatingIconName
if (-not (Test-Path -LiteralPath $taskIcon)) { throw 'The application icon was not found.' }
if (-not (Test-Path -LiteralPath $taskInternalIcon)) { throw 'The internal UI icon was not found.' }
if (-not (Test-Path -LiteralPath $taskFloatingIcon)) { throw 'The floating icon was not found.' }
$taskReadme = Get-ChildItem -LiteralPath $taskRoot -Filter '*.md' -File | Where-Object { $_.BaseName.Length -eq 4 } | Select-Object -First 1
if (-not $taskReadme) { throw 'The user guide was not found.' }
$taskRefs = @('System.dll', 'System.Core.dll', 'System.Runtime.Serialization.dll', 'System.Security.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll')
$taskEntryPoint = if ($SettingsMorphPreview) { 'DesktopTodo.SettingsMorphPreviewProgram' } else { 'DesktopTodo.Program' }
$taskArguments = @('/nologo', '/target:winexe', ('/main:' + $taskEntryPoint), '/platform:x64', '/optimize+', '/utf8output', '/warn:4', '/codepage:65001', ('/out:' + (Join-Path $taskOutput 'DeskTodo.exe')), ('/win32manifest:' + (Join-Path $taskRoot 'src\app.manifest')), ('/win32icon:' + $taskIcon), ('/resource:' + $taskInternalIcon + ',DesktopTodo.InternalIcon.png'), ('/resource:' + $taskFloatingIcon + ',DesktopTodo.FloatingIcon.png'), ('/resource:' + (Join-Path $taskRoot 'src\MainWindow.xaml') + ',DesktopTodo.MainWindow.xaml'), ('/resource:' + (Join-Path $taskRoot 'src\ReminderWindow.xaml') + ',DesktopTodo.ReminderWindow.xaml'))
if ($SettingsMorphPreview) {
    $taskArguments += '/define:SETTINGS_MORPH_PREVIEW'
    $taskArguments += @(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'ui-preview/settings-morph') -Filter '*.cs' | ForEach-Object { $_.FullName })
}
if ($MaterialPreview) {
    $taskArguments += '/define:MATERIAL_PREVIEW'
    $taskArguments += @(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'ui-preview/materials') -Filter '*.cs' | ForEach-Object { $_.FullName })
}
if ($WallpaperBlurPreview) {
    $taskArguments += '/define:WALLPAPER_PREVIEW'
    $taskArguments += @(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'ui-preview/materials/wallpaper-prototype') -Filter '*.cs' | ForEach-Object { $_.FullName })
}
foreach ($taskRef in $taskRefs) { $taskArguments += '/reference:' + (Join-Path $taskFramework $taskRef) }
$taskArguments += ('/resource:' + (Join-Path $taskRoot 'src\SharedControlStyles.xaml') + ',DesktopTodo.SharedControlStyles.xaml')
$taskArguments += @(Get-ChildItem -LiteralPath (Join-Path $taskRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })

& $taskCompiler @taskArguments
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'src\DesktopTodo.exe.config') -Destination (Join-Path $taskOutput 'DeskTodo.exe.config')
Copy-Item -LiteralPath $taskReadme.FullName -Destination $taskOutput
Write-Output ('Built: ' + (Join-Path $taskOutput 'DeskTodo.exe'))
if ($Test) {
    $taskTest = Start-Process -FilePath (Join-Path $taskOutput 'DeskTodo.exe') -ArgumentList @('--self-test', '--output-dir', ('"' + (Join-Path $taskRoot 'qa') + '"')) -WindowStyle Hidden -PassThru -Wait
    if ($taskTest.ExitCode -ne 0) { throw 'Self-test failed. See qa\test-report.txt.' }
    Get-Content -LiteralPath (Join-Path $taskRoot 'qa\test-report.txt') -Encoding UTF8
    foreach ($taskMode in @('Windowed', 'Desktop', 'Repair')) {
        $taskQaExe = Join-Path $taskRoot ('qa\DesktopTodo.' + $taskMode + '-QA.exe')
        $taskQaArgs = @(('/main:DesktopTodo.' + $taskMode + 'QaProgram'), ('/out:' + $taskQaExe))
        $taskQaArgs += @($taskArguments | Where-Object { -not $_.StartsWith('/out:') -and -not $_.StartsWith('/main:') })
        & $taskCompiler @taskQaArgs
        if ($LASTEXITCODE -ne 0) { throw 'UI test launcher compilation failed.' }
        Copy-Item -LiteralPath (Join-Path $taskRoot 'src\DesktopTodo.exe.config') -Destination ($taskQaExe + '.config')
    }
}
