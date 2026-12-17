# GH-9 AC-1
# GH-9 AC-2
# GH-9 AC-3, AC-5
param([string]$Version = '0.1.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) ('noru-pack-test-' + [guid]::NewGuid())
try {
    New-Item -ItemType Directory -Path $temp | Out-Null
    & (Join-Path $PSScriptRoot 'pack.ps1') -Version $Version -OutputDirectory $temp
    foreach ($name in @('Noru.Sim', 'Noru.Sim.Xunit')) {
        $package = Join-Path $temp "$name.$Version.nupkg"
        if (!(Test-Path $package)) { throw "패키지 없음: $name" }
        $expected = (Get-Content "$package.sha256" -Raw).Trim().Split(' ')[0]
        if ((Get-FileHash $package -Algorithm SHA256).Hash -ne $expected) { throw "해시 불일치: $name" }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($package)
        try {
            # GH-11 AC-1
            # GH-11 AC-2
            foreach ($file in $zip.Entries) {
                if ($file.FullName -notmatch '\.(dll|pdb|nuspec)$') { continue }
                $stream = $file.Open()
                try {
                    $memory = [IO.MemoryStream]::new()
                    try { $stream.CopyTo($memory); $bytes = $memory.ToArray() } finally { $memory.Dispose() }
                } finally { $stream.Dispose() }
                foreach ($encoding in @([Text.Encoding]::UTF8, [Text.Encoding]::Unicode)) {
                    $text = $encoding.GetString($bytes)
                    if ($text -match '(?i)(/home/|/Users/|[a-z]:[\\/]Users[\\/])') {
                        throw "홈 경로 발견: $name $($file.FullName)"
                    }
                }
            }
            $entries = $zip.Entries.FullName
            foreach ($license in @('LICENSE', 'LICENSE-CAFFEINEWARE', 'NOTICE')) { if ($entries -notcontains $license) { throw "라이선스 누락: $license" } }
            if ($entries -notcontains "lib/net11.0/$name.dll") { throw "net11.0 누락: $name" }
            if ($name -eq 'Noru.Sim' -and $entries -notcontains 'lib/netstandard2.1/Noru.Sim.dll') { throw 'netstandard2.1 누락' }
            if ($name -eq 'Noru.Sim.Xunit') {
                $entry = $zip.Entries | Where-Object FullName -eq 'Noru.Sim.Xunit.nuspec'
                $reader = [IO.StreamReader]::new($entry.Open())
                try { $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
                if ($nuspec -notmatch 'id="Noru.Sim"' -or $nuspec -notmatch 'id="xunit.v3.extensibility.core"') { throw '패키지 의존 누락' }
                $xml = [xml]$nuspec
                $dependency = $xml.SelectSingleNode("//*[local-name()='dependency' and @id='Noru.Sim']")
                if ($dependency.version -ne $Version) { throw 'Noru.Sim 의존 버전 불일치' }
            }
        } finally { $zip.Dispose() }
    }
    Write-Output '패키지 시험 통과'
} finally { if (Test-Path $temp) { Remove-Item -LiteralPath $temp -Recurse -Force } }
