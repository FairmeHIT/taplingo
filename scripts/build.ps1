# 构建 WeChatCoach.exe：系统 csc.exe 直接编译（C# 5，.NET Framework 4.8），无 NuGet、无 SDK
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe not found (.NET Framework 4.x required)' }

$src = Join-Path $root 'src'
$assets = Join-Path $root 'assets'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$exe = Join-Path $dist 'WeChatCoach.exe'
$cscArgs = @(
    '/nologo'
    '/target:winexe'
    '/optimize+'
    '/platform:anycpu'
    '/codepage:65001'
    ("/out:" + $exe)
    ("/recurse:" + (Join-Path $src '*.cs'))
    '/r:System.Windows.Forms.dll'
    '/r:System.Drawing.dll'
    '/r:System.Web.Extensions.dll'
    '/r:System.Security.dll'
    '/r:System.Net.Http.dll'
    ("/win32manifest:" + (Join-Path $assets 'app.manifest'))
    ("/win32icon:" + (Join-Path $assets 'app.ico'))
    ("/resource:" + (Join-Path $assets 'app.ico') + ',WeChatCoach.app.ico')
)

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw 'csc build failed' }

$size = (Get-Item $exe).Length
Write-Host ("WeChatCoach.exe: {0:N0} bytes ({1:N1} KB)" -f $size, ($size / 1KB))
if ($size -gt 307200) { throw "Exe exceeds 300 KB budget: $size bytes" }