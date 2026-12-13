$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $repositoryRoot 'artifacts\client-cap-nhat\win-x64'
$project = Join-Path $repositoryRoot 'client\ThuVienDAU.WinForms.csproj'

& dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --output $output -p:RestoreLockedMode=true
if ($LASTEXITCODE -ne 0) { throw 'Publish client thất bại.' }

if (-not (Test-Path (Join-Path $output 'appsettings.local.json'))) {
    Copy-Item (Join-Path $repositoryRoot 'client\appsettings.example.json') (Join-Path $output 'appsettings.local.json')
}

Write-Output "Mở: $(Join-Path $output 'ThuVienDAU.exe')"
Write-Output 'Giữ toàn bộ tệp trong thư mục này. Cấu hình Server.Host/Port trong appsettings.local.json nếu chạy qua LAN.'
