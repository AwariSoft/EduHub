[CmdletBinding()]
param(
    [ValidateRange(1024,65535)][int]$Port = 7443,
    [switch]$PrepareOnly
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runId = [Guid]::NewGuid().ToString('N')
$root = Join-Path ([IO.Path]::GetTempPath()) "EduHub-Graduation-$runId"
$thumbnails = Join-Path $root 'thumbnails'
$null = New-Item -ItemType Directory -Path $thumbnails
$clip = Join-Path $root 'demo.mp4'
$thumbnail = Join-Path $thumbnails 'source.png'

function Test-Tcp([int]$targetPort) {
    $socket = [Net.Sockets.TcpClient]::new()
    try { $socket.Connect('127.0.0.1',$targetPort); return $true }
    catch [Net.Sockets.SocketException] { return $false }
    finally { $socket.Dispose() }
}

if (!(Test-Tcp 10000)) { throw 'Start Azurite Blob on 127.0.0.1:10000 before launching the demo.' }
if (!$PrepareOnly -and (Test-Tcp $Port)) { throw "Port $Port is in use. Pick another HTTPS port." }

& ffmpeg -nostdin -loglevel error -f lavfi -i 'testsrc2=size=640x360:rate=24' -t 12 -c:v libx264 -pix_fmt yuv420p -movflags +faststart $clip
if ($LASTEXITCODE -ne 0) { throw 'Could not create demo media.' }
& ffmpeg -nostdin -loglevel error -i $clip -frames:v 1 $thumbnail
if ($LASTEXITCODE -ne 0) { throw 'Could not create demo thumbnail.' }

$password = "Demo-$runId!9"
$env:EDUHUB_DEMO_PASSWORD = $password
try {
    & dotnet run --project (Join-Path $repo 'tools/EduHub.Demo') -c Release -- $runId $clip $thumbnail
    if ($LASTEXITCODE -ne 0) { throw 'Could not seed the isolated demo data.' }
} finally {
    Remove-Item Env:EDUHUB_DEMO_PASSWORD -ErrorAction SilentlyContinue
}

Write-Host "Demo login accounts: student@demo.eduhub.test, instructor@demo.eduhub.test, admin@demo.eduhub.test"
Write-Host "Disposable local password: $password"
Write-Host "Demo directory: $root"
if ($PrepareOnly) { return }

$settings = @{
    ASPNETCORE_ENVIRONMENT = 'Development'
    ASPNETCORE_URLS = "https://localhost:$Port"
    ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=EduHub_GraduationDemo_$runId;Integrated Security=true;TrustServerCertificate=true"
    Database__AutoMigrate = 'false'
    Seed__Enabled = 'false'
    Email__Provider = 'File'
    Email__FileDirectory = (Join-Path $root 'outbox')
    CourseThumbnails__Root = $thumbnails
    Media__ConnectionString = 'UseDevelopmentStorage=true'
    Media__VideosContainer = "graduation-$runId"
    Media__WorkerEnabled = 'false'
    Commerce__ReconciliationEnabled = 'false'
    Stripe__Enabled = 'false'
    Certificates__PublicBaseUrl = "https://localhost:$Port"
}
$previous = @{}
foreach ($key in $settings.Keys) {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
    [Environment]::SetEnvironmentVariable($key,$settings[$key],'Process')
}
try {
    Write-Host "Open https://localhost:$Port. Press Ctrl+C to stop the local app."
    & dotnet run --project (Join-Path $repo 'src/EduHub.Web') -c Release --no-launch-profile
    if ($LASTEXITCODE -ne 0) { throw 'Demo app exited unsuccessfully.' }
} finally {
    foreach ($key in $settings.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key],'Process') }
}
