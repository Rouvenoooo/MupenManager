param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "src\MupenManager\MupenManager.csproj"
$output = Join-Path $root "MupenManager"

dotnet publish $project -c $Configuration -o $output
Write-Host "Published to $output"

# One-time data migration from the old N64Manager publish folder.
$old = Join-Path $root "N64Manager"
if (Test-Path $old) {
    $userDirs = @(
        "Games", "Config", "GameData", "Emulator", "Tools", "Covers",
        "Movies", "M64s", "Savestates", "Autosaves", "Backups", "Luas", "Videos"
    )
    foreach ($dir in $userDirs) {
        $src = Join-Path $old $dir
        $dst = Join-Path $output $dir
        if (-not (Test-Path $src)) { continue }
        if (-not (Test-Path $dst)) {
            Move-Item -Path $src -Destination $dst
            Write-Host "Moved user data: $dir"
            continue
        }
        # Destination already exists (e.g. shipped Covers pack): merge files that are missing there.
        $srcFull = (Resolve-Path $src).Path
        $dstFull = (Resolve-Path $dst).Path
        $moved = 0
        Get-ChildItem $srcFull -Recurse -File | ForEach-Object {
            $rel = $_.FullName.Substring($srcFull.Length + 1)
            $target = Join-Path $dstFull $rel
            if (-not (Test-Path $target)) {
                $parent = Split-Path -Parent $target
                if (-not (Test-Path $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
                Move-Item -Path $_.FullName -Destination $target
                $moved++
            }
        }
        Write-Host "Merged user data: $dir ($moved file(s))"
        $leftover = Get-ChildItem $srcFull -Recurse -File -ErrorAction SilentlyContinue
        if (-not $leftover) { Remove-Item $srcFull -Recurse -Force }
    }
    foreach ($file in @("mario_pos.txt")) {
        $src = Join-Path $old $file
        $dst = Join-Path $output $file
        if ((Test-Path $src) -and -not (Test-Path $dst)) {
            Move-Item -Path $src -Destination $dst
        }
    }
    $configFile = Join-Path $output "Config\manager.json"
    if (Test-Path $configFile) {
        $text = [IO.File]::ReadAllText($configFile)
        # Paths are stored JSON-escaped (backslashes doubled).
        $oldJson = $old.Replace("\", "\\")
        $newJson = $output.Replace("\", "\\")
        $updated = $text.Replace($oldJson, $newJson)
        if ($updated -ne $text) {
            [IO.File]::WriteAllText($configFile, $updated, (New-Object Text.UTF8Encoding($false)))
            Write-Host "Rewrote paths in Config\manager.json"
        }
    }
    $leftover = Get-ChildItem $old -Force -ErrorAction SilentlyContinue
    if (-not $leftover) {
        Remove-Item $old -Force
        Write-Host "Removed empty old folder N64Manager"
    }
}
