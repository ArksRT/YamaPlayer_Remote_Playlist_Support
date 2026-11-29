<#
Preview the optional patch to an embedded copy of YamaPlayer 2.0.0-beta.7.
Close Unity before using -Apply. Run with Windows PowerShell 5.1 or PowerShell 7.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath($ProjectPath)
if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'ProjectSettings/ProjectVersion.txt') -PathType Leaf)) {
    throw 'ProjectPath must be a Unity project root.'
}
$packageRoot = Join-Path $projectRoot 'Packages/net.kwxxw.yama-stream'
$packageJson = Join-Path $packageRoot 'package.json'
if (-not (Test-Path -LiteralPath $packageJson -PathType Leaf)) {
    throw 'Install an editable official YamaPlayer beta.7 copy under Packages/net.kwxxw.yama-stream first.'
}
$package = Get-Content -LiteralPath $packageJson -Raw -Encoding UTF8 | ConvertFrom-Json
$data = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'patch-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not ('ArksRT.RemotePlaylist.Compatibility.PatchTools' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'RemotePlaylistPatchCore.cs')
}
$manifest = New-Object ArksRT.RemotePlaylist.Compatibility.PatchManifest
$manifest.formatVersion = $data.formatVersion
$manifest.package = $data.package
$manifest.version = $data.version
$manifest.files = @(foreach ($source in $data.files) {
    $entry = New-Object ArksRT.RemotePlaylist.Compatibility.PatchEntry
    $entry.path = $source.path
    $entry.beforeSha256 = $source.beforeSha256
    $entry.afterSha256 = $source.afterSha256
    $entry.edits = @(foreach ($editData in $source.edits) {
        $edit = New-Object ArksRT.RemotePlaylist.Compatibility.PatchEdit
        $edit.offset = $editData.offset
        $edit.remove = $editData.remove
        $edit.insert = $editData.insert
        $edit
    })
    $entry
})
$changes = [ArksRT.RemotePlaylist.Compatibility.PatchTools]::Prepare($packageRoot, $manifest, $package.name, $package.version)
if ($changes.Length -eq 0) { Write-Output 'All four files already match the verified patch.'; return }
foreach ($change in $changes) { Write-Output ("Ready to patch: " + $change.RelativePath) }
if (-not $Apply) { Write-Output 'Preview complete. Close Unity and run with -Apply to back up and patch the listed files.'; return }
$backupRoot = Join-Path $projectRoot ('Backups/ArksRTYamaPatch/' + [Guid]::NewGuid().ToString('N'))
[ArksRT.RemotePlaylist.Compatibility.PatchTools]::Apply($backupRoot, $changes)
Write-Output "Patch applied. Original files are in $backupRoot"
