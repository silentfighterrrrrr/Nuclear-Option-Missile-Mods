param(
    [Parameter(Mandatory)][string]$GameDirectory,
    [string]$Output = (Join-Path $PSScriptRoot 'bin')
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GameDirectory).Path
$managed = Join-Path $game 'NuclearOption_Data/Managed'
$core = Join-Path $game 'BepInEx/core'
$sdkVersion = (& dotnet --version).Trim()
$sdkLine = & dotnet --list-sdks | Where-Object { $_.StartsWith("$sdkVersion ") } | Select-Object -First 1
if ($sdkLine -notmatch '\[(.+)\]') { throw 'Install the .NET SDK.' }
$compiler = Join-Path $Matches[1] "$sdkVersion/Roslyn/bincore/csc.dll"
$references = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' | ForEach-Object { "/reference:$($_.FullName)" })
$references += "/reference:$(Join-Path $core 'BepInEx.dll')", "/reference:$(Join-Path $core '0Harmony.dll')"
New-Item -ItemType Directory -Force -Path $Output | Out-Null
foreach ($plugin in 'Manta09', 'Kestrel07') {
    $source = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $plugin) -Filter '*.cs'
    & dotnet $compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ "/out:$(Join-Path $Output "$plugin.dll")" @references @($source.FullName)
    if ($LASTEXITCODE -ne 0) { throw "Failed to build $plugin." }
}
