param(
    [Parameter(Mandatory=$true)][int]$HostProcessId,
    [Parameter(Mandatory=$true)][string]$StatePath
)
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try {
    Add-Type -Path (Join-Path $PSScriptRoot 'NativeWindow.cs') -ReferencedAssemblies @('System.dll','System.Core.dll','System.Web.Extensions.dll')
    [FloatingChat.Controller]::Run($HostProcessId, $StatePath)
} catch {
    [Console]::Error.WriteLine($_.ToString())
    exit 1
}
