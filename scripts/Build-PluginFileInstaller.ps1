param([Parameter(Mandatory)][string]$DotNet,[Parameter(Mandatory)][string]$EtabsApiPath,[Parameter(Mandatory)][string]$OutDir)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $OutDir){throw 'Choose a new build output directory.'}
$repo=Split-Path $PSScriptRoot -Parent
$version=(& git -C $repo rev-parse HEAD); if($LASTEXITCODE){throw 'Cannot resolve source identity.'}
if((& git -C $repo status --porcelain)){throw 'Build requires a clean source commit.'}
New-Item -ItemType Directory -Path $OutDir | Out-Null
$out=(Resolve-Path -LiteralPath $OutDir).Path
$payload=Join-Path $out 'payload';New-Item -ItemType Directory -Path $payload | Out-Null
$build=Join-Path $out 'plugin-build'
& $DotNet build (Join-Path $repo 'csietabsplugin.csproj') -c Release -p:EtabsApiPath=$EtabsApiPath -o $build
if($LASTEXITCODE){throw 'Plugin build failed.'}
$include=@('OptiStruct.LoadsDesigner.dll','OptiStruct.LoadsDesigner.deps.json','OptiStruct.LoadsDesigner.runtimeconfig.json','wind-settings.json')
foreach($f in $include){Copy-Item -LiteralPath (Join-Path $build $f) -Destination $payload}
Copy-Item -LiteralPath (Join-Path $repo 'src\PluginFileInstaller\REGISTER-PLUGIN.txt') -Destination $payload
$zip=Join-Path $out 'plugin-payload.zip';Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $zip
$exe=Join-Path $out 'installer'
& $DotNet publish (Join-Path $repo 'src\PluginFileInstaller\Installer.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:PluginPayload=$zip -p:SourceRevisionId=$version -o $exe
if($LASTEXITCODE){throw 'Installer publish failed.'}
$version|Set-Content -LiteralPath (Join-Path $exe 'SOURCE-COMMIT.txt')
Get-ChildItem $exe -Filter '*.exe' | Get-FileHash -Algorithm SHA256