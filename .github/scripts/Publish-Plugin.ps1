$ErrorActionPreference = 'Stop'
function Git([string[]]$Arguments) {
    & git.exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Git failed: $($Arguments[0])" }
}
if ($env:GITHUB_REPOSITORY -cne 'WayneXXDD/QoLBar' -or $env:GITHUB_REF -cne 'refs/heads/master') { throw 'Unexpected publication target.' }
$feed = Join-Path $env:RUNNER_TEMP 'qolbar-feed'
$remote = git.exe ls-remote --heads origin refs/heads/plugin-repo
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect distribution branch.' }
if ($remote) {
    Git @('fetch','--depth=1','origin','refs/heads/plugin-repo')
    Git @('worktree','add','--detach',$feed,'FETCH_HEAD')
} else {
    Git @('worktree','add','--detach',$feed,'HEAD')
    Git @('-C',$feed,'switch','--orphan','plugin-repo')
}
$manifest = @(Get-Content -Raw artifacts/build-manifest.json | ConvertFrom-Json)[0]
$previous = Join-Path $feed 'build-manifest.json'
if (Test-Path -LiteralPath $previous) {
    $old = @(Get-Content -Raw $previous | ConvertFrom-Json)[0]
    if ([version]$old.AssemblyVersion -gt [version]$manifest.AssemblyVersion) { throw 'Refusing a downgrade.' }
}
$folder = Join-Path $feed 'plugins/WayneQoLBar'
New-Item -ItemType Directory -Force $folder | Out-Null
Copy-Item -LiteralPath artifacts/latest.zip -Destination (Join-Path $folder 'latest.zip') -Force
Copy-Item -LiteralPath artifacts/build-manifest.json -Destination $previous -Force
Copy-Item -LiteralPath artifacts/validation-report.json -Destination (Join-Path $feed 'validation-report.json') -Force
Git @('-C',$feed,'config','user.name','github-actions[bot]')
Git @('-C',$feed,'config','user.email','41898282+github-actions[bot]@users.noreply.github.com')
Git @('-C',$feed,'add','--','build-manifest.json','validation-report.json','plugins/WayneQoLBar/latest.zip')
git.exe -C $feed diff --cached --quiet
if ($LASTEXITCODE -eq 0) { Write-Host 'Package already current.'; exit 0 }
if ($LASTEXITCODE -ne 1) { throw 'Cannot inspect package changes.' }
Git @('-C',$feed,'commit','-m',"Publish QoLBar $($manifest.AssemblyVersion)")
Git @('-C',$feed,'push','origin','HEAD:refs/heads/plugin-repo')
Write-Host "Published verified QoLBar $($manifest.AssemblyVersion)"
