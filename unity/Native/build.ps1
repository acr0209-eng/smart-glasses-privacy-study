param([string]$Compiler = 'C:\msys64\ucrt64\bin\g++.exe')
$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot '../Assets/Plugins/x86_64'
New-Item -ItemType Directory -Force $dir | Out-Null
$env:PATH = (Split-Path $Compiler) + ';' + $env:PATH
Push-Location $PSScriptRoot
try {
    & $Compiler -std=c++17 -O3 -shared -static-libgcc -static-libstdc++ Encoder.cpp -o ../Assets/Plugins/x86_64/StudyEncoder.dll -lmfreadwrite -lmfplat -lmfuuid -lole32
} finally { Pop-Location }
exit $LASTEXITCODE
