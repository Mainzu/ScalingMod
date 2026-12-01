# Records the Workshop preview images in game through Sts2AgentBridge, into workshop/previews-new/ for review.
# Close the game first (it relaunches it hidden). Needs the bridge installed and ffmpeg on PATH.
#   .\workshop\record-previews.ps1 [-OutDir <folder>] [-Show]
# Look the images over, then move the ones you want into workshop/previews (the upload syncs that folder).
# Temporary captures are deleted as each image is written; previews-new is yours to delete afterwards.
param(
    [string]$OutDir = (Join-Path $PSScriptRoot 'previews-new'),
    [switch]$Show,         # launch the game visibly (through Steam) instead of on the hidden desktop
    [int]$Quality = 3      # ffmpeg JPEG quality, 2 (best) to 31; 3 keeps 1920x1080 shots under 1 MB
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$bridge = Join-Path $root '..\Sts2AgentBridge\cli'
$cli = Join-Path $bridge 'sts2.ps1'
$scenarios = Join-Path $root 'scenarios'
if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { throw 'ffmpeg not found on PATH' }
New-Item -ItemType Directory -Force $OutDir | Out-Null

function Invoke-Sts2 {
    $reply = & $cli @args
    if ($LASTEXITCODE) { throw "sts2 $($args -join ' ') failed: $reply" }
    $reply | ConvertFrom-Json
}

# Waits for turn-start banners and pickup text to fade so they don't cover the shot.
function Wait-Calm([double]$Seconds = 3.5) { Start-Sleep -Milliseconds ([int]($Seconds * 1000)) }

# Grabs one full-size frame and writes it as <name>.jpg.
function Save-Shot([string]$Name) {
    $cap = Invoke-Sts2 capture 0.05 -Fps 30 -Scale 1 -Name $Name
    $png = Join-Path $cap.dir 'frame_000.png'
    $jpg = Join-Path $OutDir "$Name.jpg"
    ffmpeg -v error -y -i $png -q:v $Quality $jpg
    if ($LASTEXITCODE) { throw "ffmpeg failed on $png" }
    Remove-Item $cap.dir -Recurse -Force
    Write-Host ("  {0}.jpg  {1:N0} KB" -f $Name, ((Get-Item $jpg).Length / 1KB))
}

# Index of the first option on the current screen whose label matches.
function Find-Option([string]$Pattern) {
    $options = (Invoke-Sts2 screen).options
    $hit = $options | Where-Object { $_.label -match $Pattern } | Select-Object -First 1
    if (-not $hit) { throw "No option matching '$Pattern': $(($options.label) -join ' | ')" }
    $hit.index
}

function Wait-Screen([string]$Screen, [int]$TimeoutS = 15) {
    $deadline = (Get-Date).AddSeconds($TimeoutS)
    while ((Invoke-Sts2 state).screen -ne $Screen) {
        if ((Get-Date) -gt $deadline) { throw "Screen never became '$Screen'" }
        Start-Sleep -Milliseconds 200
    }
}

$launch = @{ Mod = $root; Mods = 'ScalingMod'; Scenario = (Join-Path $scenarios 'preview-early.json'); Publish = $true }
if ($Show) { $launch.Show = $true }

Write-Host 'Early run (scaling 0.47)'
& (Join-Path $bridge 'dev-loop.ps1') @launch | Out-Null
if ($LASTEXITCODE) { throw 'dev-loop failed' }
Wait-Calm

Invoke-Sts2 hover 'relic SCALINGMOD-SCALING_RELIC' | Out-Null
Save-Shot '02-relic-tooltip'

Invoke-Sts2 hover 'enemy 1' | Out-Null
Save-Shot '06-enemy-tooltip'
Invoke-Sts2 hover none | Out-Null

Invoke-Sts2 console 'kill all' | Out-Null
Wait-Screen rewards
Wait-Calm 1.5
Invoke-Sts2 hover "reward $(Find-Option 'Scaling')" | Out-Null
Save-Shot '01-loot-preview'
Invoke-Sts2 hover none | Out-Null

Invoke-Sts2 choose (Find-Option 'Gold') | Out-Null
Save-Shot '07-gain-feedback'

Write-Host 'Late run (scaling 0.90 -> 1.00)'
& (Join-Path $bridge 'run-scenario.ps1') -Scenario (Join-Path $scenarios 'preview-late.json') | Out-Null
Wait-Calm

Invoke-Sts2 console 'scaling add 0.1' | Out-Null
Wait-Screen popup
Wait-Calm 1
Save-Shot '03-milestone'
Invoke-Sts2 choose 0 | Out-Null
Wait-Screen popup
Wait-Calm 1
Save-Shot '04-relic-repeat'
# Answer the remaining relic popups.
while ((Invoke-Sts2 state).screen -eq 'popup') { Invoke-Sts2 choose 0 | Out-Null; Start-Sleep -Milliseconds 800 }
Wait-Calm

Invoke-Sts2 hover 'relic SCALINGMOD-SCALING_RELIC' | Out-Null
Save-Shot '05-late-relic-tooltip'
Invoke-Sts2 hover 'relic AKABEKO' | Out-Null
Save-Shot '08-scaled-relic'
Invoke-Sts2 hover none | Out-Null

Invoke-Sts2 quit | Out-Null
Write-Host "Done: $OutDir"
