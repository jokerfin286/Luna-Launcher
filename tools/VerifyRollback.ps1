# Run in Windows PowerShell 5.1 against trusted local Luna releases.
[CmdletBinding()]
param([string]$Previous,[string]$Current)
if(!$Previous){$Previous=Join-Path $PSScriptRoot '..\releases\2.1.1\Luna.exe'}
if(!$Current){$Current=Join-Path $PSScriptRoot '..\build\Luna.exe'}
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -ne 'Desktop'){throw 'Use Windows PowerShell 5.1'}
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('luna-compat-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($fixture) | Out-Null
function Get-LunaLibraryType([string]$Path,[string]$Expected){
    $app=[Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath $Path).Path)
    if($app.GetName().Version.ToString(3) -ne $Expected){throw 'Unexpected application version'}
    return $app.GetType('Luna.Library',$true)
}
function Open-LunaFixture([type]$Type){
    return $Type.GetConstructor([type[]]@([string],[string])).Invoke([object[]]@([string]$fixture,$null))
}
$old=Get-LunaLibraryType $Previous '2.1.1'
$new=Get-LunaLibraryType $Current '2.2.0'
$lib=Open-LunaFixture $old
$id=$lib.Current.id
$lib.Current.effect='rain'
$lib.Save()
$world=Join-Path $fixture "Games\instances\$id\saves\Fixture"
[IO.Directory]::CreateDirectory($world) | Out-Null
$file=Join-Path $world 'level.dat'
[IO.File]::WriteAllText($file,'test world')
$lib=Open-LunaFixture $new
if($lib.Current.id -ne $id -or $lib.Current.effect -ne 'rain'){throw 'Upgrade failed'}
$lib.RememberGame($null,'Fixture',[DateTime]::UtcNow)
$lib.Put($null,'Created in 2.2','Fabric','1.21.1','grass')
$lib=Open-LunaFixture $old
if($lib.Current.name -ne 'Created in 2.2'){throw 'Rollback failed'}
$lib.State.current=$id
$lib.Save()
$lib=Open-LunaFixture $new
if($lib.Current.id -ne $id -or $lib.Current.effect -ne 'rain' -or [IO.File]::ReadAllText($file) -ne 'test world'){throw 'Profile or world changed'}
'PASS 2.1.1 -> 2.2.0 -> 2.1.1 -> 2.2.0, profile, effect and world fixture'
