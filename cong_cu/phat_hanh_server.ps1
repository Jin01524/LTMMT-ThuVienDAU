$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $repositoryRoot 'artifacts\server-khoi-chay\win-x64'
$project = Join-Path $repositoryRoot 'server_launcher\ThuVienDAU.ServerLauncher.csproj'

& dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --output $output -p:RestoreLockedMode=true
if ($LASTEXITCODE -ne 0) { throw 'Publish cửa sổ server thất bại.' }

# Never copy developer credentials. Existing settings in a previously used output folder are preserved.
Write-Output "Mở: $(Join-Path $output 'ThuVienDAU.ServerLauncher.exe')"
Write-Output 'Giữ toàn bộ tệp trong thư mục này. Cài/bật MySQL Server và nhập thông tin kết nối trong cửa sổ.'
