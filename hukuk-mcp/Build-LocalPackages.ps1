[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../paketler'),
    [string]$BuildDirectory = (Join-Path $PSScriptRoot '../../work/package-build')
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
$buildRoot = [IO.Path]::GetFullPath($BuildDirectory)
$singleOutput = Join-Path $outputRoot 'win-x64'
$toolOutput = Join-Path $outputRoot 'nuget'
$runtimeVersion = '10.0.15'

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $args" }
}

function Find-RestoredPackage([string]$PackageId, [string]$Version, $Folders) {
    foreach ($folder in $Folders.PSObject.Properties.Name) {
        $candidate = Join-Path $folder "$($PackageId.ToLowerInvariant())/$Version"
        if ([IO.Directory]::Exists($candidate)) { return $candidate }
    }
    throw "Restored package missing: $PackageId $Version"
}

Push-Location $PSScriptRoot
try {
    $projectFile = Join-Path $PSScriptRoot 'HukukMcp.csproj'
    $project = [xml](Get-Content -LiteralPath $projectFile -Raw)
    $version = $project.Project.PropertyGroup.Version
    $packageId = $project.Project.PropertyGroup.PackageId
    $toolCommand = $project.Project.PropertyGroup.ToolCommandName
    $common = @('-c', 'Release', '--disable-build-servers', '-p:RestoreLockedMode=true',
        '-p:RestoreSources=https://api.nuget.org/v3/index.json', '-p:DebugType=None', '-p:DebugSymbols=false')
    $single = @(
        '--artifacts-path', (Join-Path $buildRoot 'single'), '--output', $singleOutput,
        '--runtime', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        "-p:RuntimeFrameworkVersion=$runtimeVersion", '-p:NuGetLockFilePath=packages.win-x64.lock.json'
    )
    Invoke-Dotnet publish $projectFile @common @single
    Invoke-Dotnet pack $projectFile @common --artifacts-path (Join-Path $buildRoot 'tool') --output $toolOutput '-p:PackAsTool=true'

    $artifacts = @("win-x64/HukukMcp.exe", "nuget/$packageId.$version.nupkg")
    if (@(Get-ChildItem -LiteralPath $singleOutput -Force).Count -ne 1) {
        throw 'The Windows output directory must contain exactly one executable.'
    }
    $checksums = foreach ($relative in $artifacts) {
        $hash = Get-FileHash -LiteralPath (Join-Path $outputRoot $relative) -Algorithm SHA256
        "$($hash.Hash.ToLowerInvariant())  $relative"
    }
    $checksums | Set-Content -LiteralPath (Join-Path $outputRoot 'SHA256SUMS.txt') -Encoding ascii
    '<configuration><packageSources><clear/><add key="hukuk-mcp-local" value="./nuget"/></packageSources></configuration>' |
        Set-Content -LiteralPath (Join-Path $outputRoot 'NuGet.offline.config') -Encoding utf8

    $lock = Get-Content -LiteralPath './packages.lock.json' -Raw | ConvertFrom-Json
    $singleAssets = Get-Content -LiteralPath (Join-Path $buildRoot 'single/obj/HukukMcp/project.assets.json') -Raw | ConvertFrom-Json
    $dependencies = foreach ($item in $lock.dependencies.'net10.0'.PSObject.Properties) {
        $prefix = Find-RestoredPackage $item.Name $item.Value.resolved $singleAssets.packageFolders
        $nuspec = [xml](Get-Content -LiteralPath (Join-Path $prefix "$($item.Name.ToLowerInvariant()).nuspec") -Raw)
        [ordered]@{
            id = $item.Name
            version = $item.Value.resolved
            relationship = $item.Value.type
            license = $nuspec.package.metadata.license.InnerText
        }
    }
    [ordered]@{
        version = $version
        sdk = (& dotnet --version | Select-Object -Last 1)
        windowsSingleFile = @{ runtimeIdentifier = 'win-x64'; embeddedRuntime = $runtimeVersion }
        localTool = @{ id = $packageId; command = $toolCommand; framework = 'net10.0'; requiredSharedRuntime = 'Microsoft.NETCore.App 10' }
        packageDependencies = @($dependencies)
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outputRoot 'dependencies.json') -Encoding utf8

    $notices = Join-Path $outputRoot 'licenses'
    New-Item -ItemType Directory -Path $notices -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $notices 'HukukMcp-MIT.txt')
    $runtime = Find-RestoredPackage 'Microsoft.NETCore.App.Runtime.win-x64' $runtimeVersion $singleAssets.packageFolders
    Copy-Item -LiteralPath (Join-Path $runtime 'LICENSE.TXT') -Destination (Join-Path $notices 'DotNet-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $runtime 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $notices 'DotNet-THIRD-PARTY-NOTICES.txt')
    Write-Output $outputRoot
}
finally { Pop-Location }
