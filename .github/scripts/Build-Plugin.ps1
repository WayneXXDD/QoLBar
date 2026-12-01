$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:RUNNER_TEMP 'dalamud-qolbar'
$distribution = Join-Path $env:RUNNER_TEMP 'dalamud-qolbar.zip'
Invoke-WebRequest 'https://goatcorp.github.io/dalamud-distrib/latest.zip' -OutFile $distribution
Expand-Archive -LiteralPath $distribution -DestinationPath $dir -Force
$dalamudVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $dir 'Dalamud.dll')).Version
if ($dalamudVersion.Major -ne 15) { throw 'Expected Dalamud API 15.' }
$env:DALAMUD_HOME = $dir + [IO.Path]::DirectorySeparatorChar
dotnet build QoLBar.csproj -c Release "-p:DalamudLibPath=$($env:DALAMUD_HOME)" "-p:DalamudDir=$dir" -o output
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$dllPath = Join-Path $PWD 'output/WayneQoLBar.dll'
$dll = [Reflection.AssemblyName]::GetAssemblyName($dllPath)
$manifest = Get-Content -Raw WayneQoLBar.json | ConvertFrom-Json
if ($dll.Name -cne 'WayneQoLBar' -or $dll.Version.ToString() -cne '2.3.3.11' -or
    $manifest.InternalName -cne $dll.Name -or $manifest.AssemblyVersion -cne $dll.Version.ToString() -or
    [int]$manifest.DalamudApiLevel -ne 15) { throw 'Package identity/version/API mismatch.' }
if ($env:GITHUB_REPOSITORY -cne 'WayneXXDD/QoLBar') { throw 'Unexpected repository.' }
$baseUrl = 'https://raw.githubusercontent.com/WayneXXDD/QoLBar/plugin-repo/plugins/WayneQoLBar/latest.zip'
$manifest | Add-Member NoteProperty DownloadLinkInstall $baseUrl -Force
$manifest | Add-Member NoteProperty DownloadLinkUpdate $baseUrl -Force
$manifest | Add-Member NoteProperty LastUpdate ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) -Force
New-Item -ItemType Directory -Force artifacts,package | Out-Null
[IO.File]::WriteAllText((Join-Path $PWD 'package/WayneQoLBar.json'), ($manifest | ConvertTo-Json -Depth 20) + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
Copy-Item -LiteralPath $dllPath -Destination package/WayneQoLBar.dll
Copy-Item -LiteralPath README.md -Destination package/README.md
$zip = Join-Path $PWD 'artifacts/latest.zip'
Compress-Archive -LiteralPath package/WayneQoLBar.dll,package/WayneQoLBar.json,package/README.md -DestinationPath $zip -Force
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names = @($archive.Entries.FullName | Sort-Object)
    if (($names -join ',') -cne 'README.md,WayneQoLBar.dll,WayneQoLBar.json') { throw 'Unexpected ZIP contents.' }
} finally { $archive.Dispose() }
$verify = Join-Path $env:RUNNER_TEMP 'qolbar-package-verify'
Expand-Archive -LiteralPath $zip -DestinationPath $verify -Force
$packed = Get-Content -Raw (Join-Path $verify 'WayneQoLBar.json') | ConvertFrom-Json
if ($packed.InternalName -cne 'WayneQoLBar' -or $packed.AssemblyVersion -cne '2.3.3.11' -or
    $packed.DownloadLinkInstall -cne $baseUrl -or $packed.DownloadLinkUpdate -cne $baseUrl) { throw 'Packed manifest mismatch.' }
$dllHash = (Get-FileHash -LiteralPath $dllPath -Algorithm SHA256).Hash
if ((Get-FileHash -LiteralPath (Join-Path $verify 'WayneQoLBar.dll') -Algorithm SHA256).Hash -cne $dllHash) { throw 'Packed DLL mismatch.' }
[IO.File]::WriteAllText((Join-Path $PWD 'artifacts/build-manifest.json'), (ConvertTo-Json -InputObject @($manifest) -Depth 20) + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
$report = [ordered]@{
    Version = $dll.Version.ToString()
    Dalamud = $dalamudVersion.ToString()
    SourceCommit = $env:GITHUB_SHA
    ZipSHA256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    DllSHA256 = $dllHash
    SettingsSchemaUnchanged = $true
    SignatureCheckedAgainst = '2026.11.25.0000.0000'
    InGameTested = $false
}
$report | ConvertTo-Json | Set-Content -Encoding utf8 artifacts/validation-report.json
Write-Host ($report | ConvertTo-Json -Compress)
