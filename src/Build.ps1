[CmdletBinding()]
param(
    [string] $CachePath = (Join-Path $PSScriptRoot '.build'),
    [string] $Destination = (Join-Path $PSScriptRoot '..\build\Luna.exe'),
    [switch] $Inspect,
    [switch] $Test
)
$ErrorActionPreference = 'Stop'
if ($Test -and $Inspect) { throw 'Choose a single test target.' }
if (($Test -or $Inspect) -and !$PSBoundParameters.ContainsKey('Destination')) { throw 'Provide a separate test executable path.' }
$cache = [IO.Path]::GetFullPath($CachePath)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
function Expand-VerifiedDependency([string] $file, [string] $url, [string] $digest, [string] $subdir) {
    $package = Join-Path $cache $file
    $bundled = Join-Path $PSScriptRoot "..\vendor\$file"
    if (Test-Path -LiteralPath $bundled) { $package = $bundled }
    if (!(Test-Path -LiteralPath $package)) {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $package -TimeoutSec 120
    }
    if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne $digest) { throw "Invalid package digest: $file" }
    $dir = Join-Path $cache $subdir
    [IO.Directory]::CreateDirectory($dir) | Out-Null
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName -notin @('portablemc.exe','build/native/x64/WebView2Loader.dll','lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.WinForms.dll')) {continue}
            $path = Join-Path $dir $entry.FullName
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$path,$true)
        }
    } finally { $archive.Dispose() }
}

# The same geometric moon and star mark is used in the title bar and taskbar.
function New-LauncherIcon([string] $path) {
    $bmp = [Drawing.Bitmap]::new(64,64)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $violet = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#9971FF'))
    $g.FillEllipse($violet,3,7,51,51)
    $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
    $g.FillEllipse([Drawing.Brushes]::Transparent,18,-2,49,47)
    $g.FillPolygon([Drawing.Brushes]::White,[Drawing.Point[]]@('43,2','47,15','60,19','47,23','43,36','39,23','26,19','39,15'))
    $g.Dispose()
    $violet.Dispose()
    $ico = [Drawing.Icon]::FromHandle($bmp.GetHicon())
    $out = [IO.File]::Create($path)
    try {$ico.Save($out)} finally {$out.Dispose(); $ico.Dispose(); $bmp.Dispose()}
}

[IO.Directory]::CreateDirectory($cache) | Out-Null
Expand-VerifiedDependency 'portablemc.zip' 'https://github.com/theorzr/portablemc/releases/download/v5.0.6/portablemc-5.0.6-windows-x86_64-msvc.zip' 'e693a0d05bbf87411ae5c0967e04c2f461ec2005cbbdf6536e4195ff3fafac89' 'pmc'
Expand-VerifiedDependency 'webview2.zip' 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4402.50/microsoft.web.webview2.1.0.4402.50.nupkg' 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B' 'webview'
New-LauncherIcon "$cache\Luna.ico"
$opts = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/warn:4',"/out:$Destination","/win32icon:$cache\Luna.ico","/win32manifest:$PSScriptRoot\native\app.manifest")
$opts += @('/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.Xml.Linq.dll','/r:System.Deployment.dll','/r:System.Security.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
foreach ($lib in 'Core','WinForms') {
    $name = "Microsoft.Web.WebView2.$lib.dll"
    $path = "$cache\webview\lib\net462\$name"
    $opts += @("/r:$path","/resource:$path,$name")
}
$opts += @("/resource:$cache\pmc\portablemc.exe,portablemc.exe","/resource:$cache\webview\build\native\x64\WebView2Loader.dll,WebView2Loader.dll")
$webRoot = Join-Path $PSScriptRoot 'ui'
foreach ($file in Get-ChildItem -LiteralPath $webRoot -Recurse -File) {
    $url = $file.FullName.Substring($webRoot.Length).Replace('\','/')
    $opts += "/resource:$($file.FullName),ui$url"
}
if ($Test) { $opts += @('/target:exe','/main:Luna.Tests',"$PSScriptRoot\tests\Tests.cs") }
else { $opts += '/target:winexe' }
if ($Inspect) { $opts += @('/define:INSPECT',"$PSScriptRoot\tests\Inspect.cs") }
$opts += (Get-ChildItem -LiteralPath "$PSScriptRoot\native" -Filter '*.cs').FullName
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Destination))) | Out-Null
& $compiler @opts
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)" }
Get-Item -LiteralPath $Destination | Select-Object Name,Length
