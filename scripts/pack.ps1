param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$')][string]$Version,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
foreach ($name in @('Noru.Sim', 'Noru.Sim.Xunit')) {
    dotnet pack (Join-Path $root "src/$name/$name.csproj") -c Release -o $OutputDirectory "-p:PackageVersion=$Version" "-p:Version=$Version" "-p:ContinuousIntegrationBuild=true" "-p:DebugType=portable"
    if ($LASTEXITCODE -ne 0) { throw "패키지 생성 실패: $name" }
    $package = Join-Path $OutputDirectory "$name.$Version.nupkg"
    if (!(Test-Path -LiteralPath $package)) { throw "패키지 없음: $name" }
    $hash = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$package.sha256", "$hash  $name.$Version.nupkg`n", [Text.UTF8Encoding]::new($false))
}
