[CmdletBinding()]
param([switch]$Network,[switch]$Inspect)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root ('build\checks-'+[guid]::NewGuid().ToString('N'))
$script=Join-Path $root 'src\Build.ps1'
& $script -Test -Destination "$out\Tests.exe"
$options=@([IO.Path]::GetTempPath().TrimEnd([char]92))
if($Network){$options+='--network'}
& "$out\Tests.exe" @options
if($LASTEXITCODE){throw "Tests failed ($LASTEXITCODE)"}
if($Inspect){
    & $script -Inspect -Destination "$out\Inspect.exe"
    $saved=@($env:LUNA_TEST_HOME,$env:LUNA_SHORT,$env:LUNA_NETWORK_TEST)
    try{
        $env:LUNA_TEST_HOME="$out\ui"
        $env:LUNA_SHORT='0'
        $env:LUNA_NETWORK_TEST=if($Network){'1'}else{'0'}
        $proc=Start-Process -FilePath "$out\Inspect.exe" -WindowStyle Hidden -PassThru
        if(!$proc.WaitForExit(100000)){throw "Timeout. Check process $($proc.Id) in $out"}
        if($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$out\ui\verified.txt")){throw "Inspect failed. See $out\ui"}
        Get-Content -LiteralPath "$out\ui\verified.txt"
    }finally{
        $env:LUNA_TEST_HOME,$env:LUNA_SHORT,$env:LUNA_NETWORK_TEST=$saved
    }
}
