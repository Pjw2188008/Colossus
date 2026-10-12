param(
    [string]$DotnetPath = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$projectFile = Join-Path $projectRoot 'Assembly-CSharp.csproj'
if (!(Test-Path -LiteralPath $projectFile)) {
    throw 'Generate Assembly-CSharp.csproj from Unity before running this check.'
}

if (!(Get-Command $DotnetPath -ErrorAction SilentlyContinue)) {
    $DotnetPath = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
}

$sdkLines = @(& $DotnetPath --list-sdks)
if ($LASTEXITCODE -ne 0) { throw 'Unable to list .NET SDKs.' }
$sdk = $sdkLines | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'A .NET SDK is required.' }
$compiler = Join-Path $Matches[2] ($Matches[1] + '\Roslyn\bincore\csc.dll')

[xml]$project = Get-Content -LiteralPath $projectFile
$defines = @($project.Project.PropertyGroup.DefineConstants | Where-Object { $_ })[0].Split(';')
$references = @($project.Project.ItemGroup.Reference | ForEach-Object {
    if ($_.HintPath) {
        $path = [string]$_.HintPath
        if (![IO.Path]::IsPathRooted($path)) { $path = Join-Path $projectRoot $path }
        if (!(Test-Path -LiteralPath $path)) {
            throw "Missing reference: $path. Open Unity and regenerate the project files."
        }
        $path
    }
})
# Photon projects are already compiled by Unity; do not rebuild vendor sources.
$references += Get-ChildItem (Join-Path $projectRoot 'Library\ScriptAssemblies') -Filter 'Photon*.dll' |
    Select-Object -ExpandProperty FullName
$references = @($references | Sort-Object -Unique)
$sources = @('Assets\Script', 'Assets\Boss2', 'Assets\Boss3', 'Assets\FinBoss') | ForEach-Object {
    Get-ChildItem (Join-Path $projectRoot $_) -Recurse -Filter '*.cs' | Select-Object -ExpandProperty FullName
}
$outputDirectory = Join-Path $projectRoot 'Temp\ScriptValidation'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

foreach ($configuration in @('Editor', 'Player')) {
    $activeDefines = @($defines)
    if ($configuration -eq 'Player') {
        $activeDefines = @($defines | Where-Object { $_ -notlike 'UNITY_EDITOR*' })
    }
    $arguments = @('/nologo', '/target:library', '/langversion:9.0', '/nostdlib+', '/utf8output', '/warn:4')
    $arguments += '/define:' + ($activeDefines -join ';')
    $arguments += '/out:"' + (Join-Path $outputDirectory "Assembly-CSharp.$configuration.dll") + '"'
    $arguments += $references | ForEach-Object { '/reference:"' + $_ + '"' }
    $arguments += $sources | ForEach-Object { '"' + $_ + '"' }
    $responseFile = Join-Path $outputDirectory "$configuration.rsp"
    [IO.File]::WriteAllLines($responseFile, [string[]]$arguments, (New-Object Text.UTF8Encoding($false)))
    & $DotnetPath $compiler "@$responseFile"
    if ($LASTEXITCODE -ne 0) { throw "$configuration script compilation failed." }
    Write-Host "$configuration script compilation passed ($($sources.Count) files)."
}

Write-Host 'This checks C# compilation with the local Unity references; it does not run Play Mode or multiplayer tests.'
