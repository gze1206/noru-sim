param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($Package)
try {
    foreach ($file in $zip.Entries) {
        if ($file.FullName -notmatch '\.(dll|pdb|nuspec)$') { continue }
        $stream = $file.Open()
        try {
            $memory = [IO.MemoryStream]::new()
            try { $stream.CopyTo($memory); $bytes = $memory.ToArray() } finally { $memory.Dispose() }
        } finally { $stream.Dispose() }
        foreach ($encoding in @([Text.Encoding]::UTF8, [Text.Encoding]::Unicode)) {
            $text = $encoding.GetString($bytes)
            if ($text -match '(?i)(/home/|/Users/|[a-z]:[\\/]Users[\\/])') { throw "홈 경로 발견: $($file.FullName)" }
        }
    }
} finally { $zip.Dispose() }
