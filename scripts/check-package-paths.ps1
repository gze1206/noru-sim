param([Parameter(Mandatory)][string]$Package)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($Package)
try {
    foreach ($file in $zip.Entries) {
        $stream = $file.Open()
        try {
            $memory = [IO.MemoryStream]::new()
            try { $stream.CopyTo($memory); $bytes = $memory.ToArray() } finally { $memory.Dispose() }
        } finally { $stream.Dispose() }
        $textVariants = @([Text.Encoding]::UTF8.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes))
        if ($bytes.Length -gt 1) { $textVariants += [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1) }
        if ($file.FullName -match '\.dll$' -and [Text.Encoding]::ASCII.GetString($bytes).Contains('MPDB')) { throw "내장 PDB 거부: $($file.FullName)" }
        foreach ($text in $textVariants) {
            for ($i = 0; $i -lt 3; $i++) {
                $text = [uri]::UnescapeDataString($text).Replace('\\', '\')
                if ($text -match '(?i)(/home/|/Users/|[a-z]:[\\/]Users[\\/])') { throw "홈 경로 발견: $($file.FullName)" }
            }
        }
    }
} finally { $zip.Dispose() }
