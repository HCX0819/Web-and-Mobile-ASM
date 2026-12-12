# Downloads the sample photos used by SeedData from Pexels (free stock photos).
# The photos are already in this folder, so you only need this script to change one.
#
#   1. Get a free API key at https://www.pexels.com/api/
#   2. In PowerShell, from the project folder:
#        $env:PEXELS_API_KEY = "your-key"
#        powershell -ExecutionPolicy Bypass -File SeedPhotos\fetch-photos.ps1
#
# Existing photos are kept. To replace one, delete its file (or change its "Pick" number to
# take a different search result) and run the script again. Never save the key in a file.

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$key = $env:PEXELS_API_KEY
if (-not $key) { throw 'Set the PEXELS_API_KEY environment variable first (see the top of this script).' }

# Folder = the wwwroot/uploads sub-folder the seed copies the photo into. Pick = which search result (0 = first).
$photos = @(
    @{ Folder = 'facilities'; File = 'badminton.jpg';      Query = 'indoor badminton court';      Pick = 0 }
    @{ Folder = 'facilities'; File = 'bbq.jpg';            Query = 'outdoor barbecue grill';      Pick = 0 }
    @{ Folder = 'facilities'; File = 'hall.jpg';           Query = 'banquet hall tables chairs';  Pick = 0 }
    @{ Folder = 'facilities'; File = 'tennis.jpg';         Query = 'tennis court';                Pick = 0 }
    @{ Folder = 'facilities'; File = 'gym.jpg';            Query = 'gym treadmills';              Pick = 0 }
    @{ Folder = 'facilities'; File = 'karaoke.jpg';        Query = 'karaoke microphone';          Pick = 2 }

    @{ Folder = 'posts';      File = 'study-table.jpg';    Query = 'wooden writing desk';         Pick = 5 }
    @{ Folder = 'posts';      File = 'stroller.jpg';       Query = 'baby pram';                   Pick = 0 }
    @{ Folder = 'posts';      File = 'drill.jpg';          Query = 'cordless power drill';        Pick = 0 }
    @{ Folder = 'posts';      File = 'bicycle.jpg';        Query = 'kids bicycle';                Pick = 0 }
    @{ Folder = 'posts';      File = 'pothos.jpg';         Query = 'pothos plant pot';            Pick = 0 }

    @{ Folder = 'complaints'; File = 'leaking-pipe.jpg';   Query = 'leaking pipe under sink';     Pick = 0 }
    @{ Folder = 'complaints'; File = 'corridor-light.jpg'; Query = 'corridor ceiling light';      Pick = 0 }
    @{ Folder = 'complaints'; File = 'lift.jpg';           Query = 'elevator doors';              Pick = 0 }
    @{ Folder = 'complaints'; File = 'rubbish.jpg';        Query = 'garbage bags pile';           Pick = 0 }
    @{ Folder = 'complaints'; File = 'cockroach.jpg';      Query = 'cockroach floor';             Pick = 0 }
    @{ Folder = 'complaints'; File = 'broken-bench.jpg';   Query = 'broken wooden bench';         Pick = 0 }
    @{ Folder = 'complaints'; File = 'barrier.jpg';        Query = 'parking barrier gate';        Pick = 0 }
    @{ Folder = 'complaints'; File = 'socket.jpg';         Query = 'electrical outlet';           Pick = 0 }
)

# Credits are kept in credits.csv (Pexels asks apps to credit photographers where possible).
$root = $PSScriptRoot
$creditsFile = Join-Path $root 'credits.csv'
$credits = @{}
if (Test-Path $creditsFile) { Import-Csv $creditsFile | ForEach-Object { $credits["$($_.Folder)/$($_.File)"] = $_ } }

foreach ($p in $photos) {
    $dir = Join-Path $root $p.Folder
    $target = Join-Path $dir $p.File
    if (Test-Path $target) { Write-Host "keep     $($p.Folder)/$($p.File)"; continue }
    New-Item -ItemType Directory -Force $dir | Out-Null

    $url = 'https://api.pexels.com/v1/search?orientation=landscape&per_page=10&query=' + [Uri]::EscapeDataString($p.Query)
    $result = Invoke-RestMethod -Uri $url -Headers @{ Authorization = $key }
    if ($result.photos.Count -le $p.Pick) { Write-Warning "No result $($p.Pick) for '$($p.Query)'"; continue }
    $photo = $result.photos[$p.Pick]

    # 960 x 600 (16:10, the shape of the .photo cards), compressed: well under the 2 MB upload limit.
    Invoke-WebRequest -Uri ($photo.src.original + '?auto=compress&cs=tinysrgb&fit=crop&w=960&h=600') -OutFile $target -UseBasicParsing

    $credits["$($p.Folder)/$($p.File)"] = [pscustomobject]@{
        Folder = $p.Folder; File = $p.File; Photographer = $photo.photographer; PexelsUrl = $photo.url; Description = $photo.alt
    }
    Write-Host ("saved    {0}/{1}  ({2:N0} KB, {3})" -f $p.Folder, $p.File, ((Get-Item $target).Length / 1KB), $photo.photographer)
}

$credits.Values | Sort-Object Folder, File | Export-Csv $creditsFile -NoTypeInformation -Encoding UTF8
