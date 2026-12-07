[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageDirectory,
    [Parameter(Mandatory)][string]$ClientAssembly,
    [string]$RunRoot = (Join-Path ([IO.Path]::GetTempPath()) ('hukuk-mcp-package-' + [guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if (-not $IsWindows) { throw 'Windows acceptance requires PowerShell 7 on Windows.' }
$packageRoot = (Resolve-Path -LiteralPath $PackageDirectory).Path
$client = (Resolve-Path -LiteralPath $ClientAssembly).Path
$sandboxRoot = [IO.Path]::GetFullPath($RunRoot)
if (Test-Path -LiteralPath $sandboxRoot) { throw 'Provide a new acceptance directory.' }
$dotnet = (Get-Command dotnet -CommandType Application).Source
$single = Join-Path $packageRoot 'win-x64/HukukMcp.exe'
$meta = Get-Content -LiteralPath (Join-Path $packageRoot 'dependencies.json') -Raw | ConvertFrom-Json
$config = Join-Path $packageRoot 'NuGet.offline.config'
foreach ($line in Get-Content -LiteralPath (Join-Path $packageRoot 'SHA256SUMS.txt')) {
    if ($line -notmatch '^([a-f0-9]{64})  (win-x64/HukukMcp\.exe|nuget/[A-Za-z0-9.-]+\.nupkg)$') {
        throw 'Unexpected checksum entry.'
    }
    $expected = $Matches[1]
    $actual = Get-FileHash -LiteralPath (Join-Path $packageRoot $Matches[2]) -Algorithm SHA256
    if ($actual.Hash.ToLowerInvariant() -ne $expected) { throw "Checksum mismatch: $($actual.Path)" }
}

function Invoke-Dotnet {
    & $dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $args" }
}

function Assert-Version([string]$Command, [string[]]$Arguments) {
    $reported = & $Command @Arguments --version
    if ($LASTEXITCODE -ne 0 -or @($reported).Count -ne 1 -or $reported -ne $meta.version) {
        throw "Version check failed: $Command $reported"
    }
}

New-Item -ItemType Directory -Path $sandboxRoot | Out-Null
$environment = @{
    DOTNET_CLI_HOME = (Join-Path $sandboxRoot 'dotnet-cli')
    DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    DOTNET_NOLOGO = '1'
    DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
    NUGET_PACKAGES = (Join-Path $sandboxRoot 'nuget-packages')
    NUGET_HTTP_CACHE_PATH = (Join-Path $sandboxRoot 'nuget-http')
    NUGET_PLUGINS_CACHE_PATH = (Join-Path $sandboxRoot 'nuget-plugins')
    NUGET_SCRATCH = (Join-Path $sandboxRoot 'nuget-scratch')
    DOTNET_BUNDLE_EXTRACT_BASE_DIR = (Join-Path $sandboxRoot 'bundles')
}
$originalEnvironment = @{}
foreach ($variable in $environment.Keys) {
    $originalEnvironment[$variable] = [Environment]::GetEnvironmentVariable($variable, 'Process')
    [Environment]::SetEnvironmentVariable($variable, $environment[$variable], 'Process')
}

Push-Location $sandboxRoot
try {
    '{"sdk":{"version":"10.0.100","rollForward":"latestFeature","allowPrerelease":false}}' |
        Set-Content -LiteralPath './global.json' -Encoding utf8
    $fixture = Join-Path $sandboxRoot 'fixture.txt'
    'Sentetik MCP kurulum belgesi' | Set-Content -LiteralPath $fixture -Encoding utf8
    $sourceManifest = Join-Path $sandboxRoot 'public.json'
    @{ scope = 'public'; documents = @(@{
        id = 'package-fixture'; path = 'fixture.txt'; title = 'Sentetik belge'; sourceLabel = 'Paket testi'
        sha256 = (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash
    }) } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $sourceManifest -Encoding utf8

    $standalone = Join-Path $sandboxRoot 'standalone'
    New-Item -ItemType Directory -Path $standalone | Out-Null
    $binary = Join-Path $standalone 'HukukMcp.exe'
    Copy-Item -LiteralPath $single -Destination $binary
    if (@(Get-ChildItem -LiteralPath $standalone -Force).Count -ne 1) { throw 'Single executable copy failed.' }
    $lastPath = $env:Path
    $dotnetRootNames = @('DOTNET_ROOT', 'DOTNET_ROOT_X64', 'DOTNET_HOST_TRACE', 'DOTNET_HOST_TRACEFILE')
    $dotnetRootValues = @{}
    foreach ($name in $dotnetRootNames) {
        $dotnetRootValues[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    }
    try {
        $env:DOTNET_ROOT = Join-Path $sandboxRoot 'no-shared-runtime'
        $env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
        $env:DOTNET_HOST_TRACE = '1'
        $tracePath = Join-Path $sandboxRoot 'single-host-trace.txt'
        $env:DOTNET_HOST_TRACEFILE = $tracePath
        $env:Path = "$env:SystemRoot\System32;$env:SystemRoot"
        if (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue) { throw 'dotnet is still on PATH.' }
        Assert-Version $binary @()
        $trace = Get-Content -LiteralPath $tracePath -Raw
        if (-not $trace.Contains('Executing as a self-contained app') -or
            -not $trace.Contains("runtimepack.Microsoft.NETCore.App.Runtime.win-x64/$($meta.windowsSingleFile.embeddedRuntime)")) {
            throw 'The host did not select the bundled runtime.'
        }
        $env:DOTNET_HOST_TRACE = '0'
        Invoke-Dotnet $client --package-client $sourceManifest $standalone $meta.version $binary
    }
    finally {
        $env:Path = $lastPath
        foreach ($name in $dotnetRootNames) { [Environment]::SetEnvironmentVariable($name, $dotnetRootValues[$name], 'Process') }
    }
    Remove-Item -LiteralPath $binary
    if (Test-Path -LiteralPath $binary) { throw 'Standalone executable still exists.' }
    Write-Output 'Windows single-file copy and removal OK'

    $manifestDir = Join-Path $sandboxRoot '.config'
    New-Item -ItemType Directory -Path $manifestDir | Out-Null
    $manifestPath = Join-Path $manifestDir 'dotnet-tools.json'
    '{"version":1,"isRoot":true,"tools":{}}' | Set-Content -LiteralPath $manifestPath -Encoding utf8
    Invoke-Dotnet tool install $meta.localTool.id --local --tool-manifest $manifestPath --version $meta.version --configfile $config
    $runTool = @('tool', 'run', $meta.localTool.command, '--')
    Assert-Version $dotnet $runTool
    Invoke-Dotnet $client --package-client $sourceManifest $sandboxRoot $meta.version $dotnet @runTool
    Invoke-Dotnet tool uninstall $meta.localTool.id --local
    $toolManifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if (@($toolManifest.tools.PSObject.Properties).Count -ne 0) { throw 'The local manifest still lists a tool.' }
    & $dotnet @runTool --version 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { throw 'The removed local tool can still be launched.' }

    $shimDirectory = Join-Path $sandboxRoot 'shims'
    Invoke-Dotnet tool install $meta.localTool.id --tool-path $shimDirectory --version $meta.version --configfile $config
    $shim = Join-Path $shimDirectory "$($meta.localTool.command).exe"
    Assert-Version $shim @()
    Invoke-Dotnet $client --package-client $sourceManifest $sandboxRoot $meta.version $shim
    Invoke-Dotnet tool uninstall $meta.localTool.id --tool-path $shimDirectory
    if (Test-Path -LiteralPath $shim) { throw 'The removed tool shim still exists.' }
    Write-Output "Windows offline SDK-local and tool-path install/uninstall OK · $sandboxRoot"
}
finally {
    Pop-Location
    foreach ($variable in $environment.Keys) {
        [Environment]::SetEnvironmentVariable($variable, $originalEnvironment[$variable], 'Process')
    }
}
