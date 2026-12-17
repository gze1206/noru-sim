# GH-9 AC-1, AC-2, AC-3, AC-5
param([string]$Version = '0.1.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) ('noru-pack-test-' + [guid]::NewGuid())
try {
    New-Item -ItemType Directory -Path $temp | Out-Null
    foreach ($name in @('Noru.Sim', 'Noru.Sim.Xunit')) {
        dotnet pack (Join-Path $root "src/$name/$name.csproj") -c Release -o $temp "-p:PackageVersion=$Version"
        if ($LASTEXITCODE -ne 0) { throw '패키지 생성 실패' }
    }
    foreach ($name in @('Noru.Sim', 'Noru.Sim.Xunit')) {
        $package = Join-Path $temp "$name.$Version.nupkg"
        if (!(Test-Path $package)) { throw "패키지 없음: $name" }
        $expected = (Get-Content "$package.sha256" -Raw).Trim().Split(' ')[0]
        if ((Get-FileHash $package -Algorithm SHA256).Hash -ne $expected) { throw "해시 불일치: $name" }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($package)
        try {
            $entries = $zip.Entries.FullName
            if ($entries -notcontains "lib/net11.0/$name.dll") { throw "net11.0 누락: $name" }
            if ($name -eq 'Noru.Sim' -and $entries -notcontains 'lib/netstandard2.1/Noru.Sim.dll') { throw 'netstandard2.1 누락' }
            if ($name -eq 'Noru.Sim.Xunit') {
                $entry = $zip.Entries | Where-Object FullName -eq 'Noru.Sim.Xunit.nuspec'
                $reader = [IO.StreamReader]::new($entry.Open())
                try { $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
                if ($nuspec -notmatch 'id="Noru.Sim"' -or $nuspec -notmatch 'id="xunit.v3.extensibility.core"') { throw '패키지 의존 누락' }
                if ($nuspec -notmatch [regex]::Escape($Version)) { throw '패키지 버전 누락' }
            }
        } finally { $zip.Dispose() }
    }
    Write-Output '패키지 시험 통과'
} finally { if (Test-Path $temp) { Remove-Item -LiteralPath $temp -Recurse -Force } }

