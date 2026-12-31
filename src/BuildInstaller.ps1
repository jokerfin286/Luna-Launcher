[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root 'build'
$cache=Join-Path $PSScriptRoot '.build'
& "$PSScriptRoot\Build.ps1" -CachePath $cache -Destination "$out\Luna.exe"
$version=[Reflection.AssemblyName]::GetAssemblyName("$out\Luna.exe").Version.ToString(3)
$archive=Join-Path $cache 'wix314.zip'
if(!(Test-Path -LiteralPath $archive)){
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip' -OutFile $archive -TimeoutSec 120
}
if((Get-FileHash $archive -Algorithm SHA256).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31'){
    throw 'WiX package checksum mismatch'
}
$wix=Join-Path $cache 'wix314'
Expand-Archive -LiteralPath $archive -DestinationPath $wix -Force
$msi=Join-Path $out "Luna-Launcher-$version-x64.msi"
& "$wix\candle.exe" -nologo -arch x64 "-dRoot=$root" "-dOutput=$out" "-dCache=$cache" "-dVersion=$version" -out "$out\Installer.wixobj" "$PSScriptRoot\Installer.wxs"
if($LASTEXITCODE){throw "WiX compilation failed ($LASTEXITCODE)"}
& "$wix\light.exe" -nologo -ext "$wix\WixUIExtension.dll" -cultures:ru-ru -out $msi "$out\Installer.wixobj"
if($LASTEXITCODE){throw "WiX linking failed ($LASTEXITCODE)"}
Get-FileHash -LiteralPath $msi -Algorithm SHA256
