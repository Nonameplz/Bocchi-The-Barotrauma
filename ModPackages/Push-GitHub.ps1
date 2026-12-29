param(
    [ValidatePattern('^[0-9a-f]{40}$')]
    [string]$ImportCommit
)
$ErrorActionPreference = 'Stop'
$commit = '80b9c82e6bb1f1b1c796ce58f7b4602cff06de9b'
$remote = 'https://github.com/Nonameplz/Bocchi-The-Barotrauma.git'
$bundle = Join-Path $PSScriptRoot 'Bocchi-v0.5.0.bundle'
function Invoke-BocchiGit {
    & git @args
    if ($LASTEXITCODE -ne 0) { throw "Git failed at $($args[0])." }
}

# Google Drive writes Explorer icon files even inside Git's loose refs.
# Only remove recognized icon metadata. A real ref named desktop.ini is valid.
function Clear-BocchiDriveIcons([string]$directory) {
    if (-not (Test-Path -LiteralPath $directory -PathType Container)) { return }
    $folder = Get-Item -LiteralPath $directory -Force
    if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { return }
    foreach ($entry in Get-ChildItem -LiteralPath $folder.FullName -Force) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        if ($entry.PSIsContainer) {
            Clear-BocchiDriveIcons $entry.FullName
        } elseif ($entry.Name -ieq 'desktop.ini' -and $entry.Length -le 2048) {
            $text = [IO.File]::ReadAllText($entry.FullName)
            if ($text -notmatch '^\s*\[\.ShellClassInfo\]\r?\nIconResource=[A-Z]:\\[^\r\n]*\\Google\\Drive File Stream\\[\d.]+\\GoogleDriveFS\.exe,-?\d+\s*$') { continue }
            Remove-Item -LiteralPath $entry.FullName -Force
            Write-Host "Removed Google Drive icon metadata from $($entry.FullName)"
        }
    }
}

Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $gitDir = Get-Item -Force -LiteralPath '.git'
    if (-not $gitDir.PSIsContainer -or ($gitDir.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Invoke-BocchiGit rev-parse --absolute-git-dir).Replace('/', '\') -ine $gitDir.FullName) {
        throw 'Expected the project Git directory.'
    }
    if ((Invoke-BocchiGit remote get-url --push origin) -cne $remote) { throw 'Unexpected push URL.' }
    if ((Invoke-BocchiGit symbolic-ref --short HEAD) -cne 'main') { throw 'Expected the main branch.' }
    if ((Invoke-BocchiGit config --local user.name) -cne 'Nonamplz' -or
        (Invoke-BocchiGit config --local user.email) -cne 'sh68589500@outlook.com') {
        throw 'Check the project Git identity.'
    }
    $refs = Join-Path $gitDir.FullName 'refs'
    Clear-BocchiDriveIcons $refs
    $head = git rev-parse --verify --quiet HEAD
    if ($LASTEXITCODE -eq 1) {
        if (Invoke-BocchiGit ls-files --stage) { throw 'The index already contains work. Import stopped.' }
        git cat-file -e $commit
        if ($LASTEXITCODE -ne 0) {
            Invoke-BocchiGit bundle verify $bundle
            if ((Invoke-BocchiGit bundle list-heads $bundle refs/heads/main) -cne "$commit refs/heads/main") {
                throw 'Unexpected bundle commit.'
            }
            # Import objects only. Do not create or replace any branch here.
            Invoke-BocchiGit bundle unbundle $bundle
        } else {
            Write-Host "Reusing previously imported commit $commit."
        }
        Clear-BocchiDriveIcons $refs
        Invoke-BocchiGit fsck --connectivity-only --no-reflogs $commit
        # Set the first commit and index without overwriting any working files.
        Invoke-BocchiGit update-ref refs/heads/main $commit ('0' * 40)
        Invoke-BocchiGit read-tree $commit
        $head = $commit
    } elseif ($LASTEXITCODE -ne 0) {
        throw 'Could not read the local branch.'
    }
    if ($ImportCommit -and $head -cne $ImportCommit) {
        # Accept only the requested direct successor of the current branch.
        # Loading the index without -u leaves all working files in place.
        $delta = Join-Path $PSScriptRoot 'Bocchi-project.bundle'
        Invoke-BocchiGit diff --cached --quiet
        Invoke-BocchiGit bundle verify $delta
        if ((Invoke-BocchiGit bundle list-heads $delta refs/heads/main) -cne "$ImportCommit refs/heads/main") {
            throw 'Unexpected project bundle. No files were replaced.'
        }
        Invoke-BocchiGit bundle unbundle $delta
        if ((Invoke-BocchiGit show -s --format=%P $ImportCommit) -cne $head) {
            throw 'The local branch and the project bundle have diverged.'
        }
        Clear-BocchiDriveIcons $refs
        Invoke-BocchiGit fsck --connectivity-only --no-reflogs $ImportCommit
        Invoke-BocchiGit diff --cached --quiet
        Invoke-BocchiGit update-ref refs/heads/main $ImportCommit $head
        Invoke-BocchiGit read-tree $ImportCommit
        $head = $ImportCommit
    }
    $commit = $head
    Invoke-BocchiGit log -1 --format='%h %an <%ae> %s'
    Clear-BocchiDriveIcons $refs
    Invoke-BocchiGit -c credential.https://github.com.username=Nonameplz push -u origin main
    Clear-BocchiDriveIcons $refs
    $result = Invoke-BocchiGit ls-remote --exit-code $remote refs/heads/main
    if (($result -split '\s+')[0] -cne $commit) { throw 'Could not verify remote main.' }
    Write-Host "Verified GitHub main at $commit."
} finally {
    Pop-Location
}
