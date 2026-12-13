$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'src\Anthro.Client.Xna'
$temporary = Join-Path ([System.IO.Path]::GetTempPath()) ('anthro-optional-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporary | Out-Null
try {
    foreach ($name in (Get-ChildItem -LiteralPath $source -Filter '*.cs' -File | Where-Object Name -ne 'Program.cs' | Select-Object -ExpandProperty Name)) {
        $text = Get-Content -LiteralPath (Join-Path $source $name) -Raw
        if ($name -in @('OptionalPresentation.cs', 'OptionalAudio.cs')) {
            $text = [regex]::Replace($text, '(?s)/\*(\s+private .*?)\*/', '$1')
        }
        $text = [regex]::Replace($text, '(?m)^(\s*)// (optionalAudio(?:\.| =).*|UpdateOptionalAudio\(\);|PlayOptionalUiTransition\(.*;|LoadOptionalLeaderModels\(\);|DrawOptionalLeaderScene\(.*;)\r?$', '$1$2')
        [System.IO.File]::WriteAllText((Join-Path $temporary $name), $text)
    }
    $core = [System.Security.SecurityElement]::Escape((Join-Path $root 'src\Anthro.Core\Anthro.Core.csproj'))
    $project = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <EnableNETAnalyzers>false</EnableNETAnalyzers>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$core" />
    <PackageReference Include="MonoGame.Framework.DesktopGL" Version="3.8.6.1" />
    <PackageReference Include="FontStashSharp.MonoGame" Version="1.6.2" />
  </ItemGroup>
</Project>
"@
    $projectPath = Join-Path $temporary 'OptionalExamples.csproj'
    [System.IO.File]::WriteAllText($projectPath, $project)
    & dotnet build $projectPath -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Enabled optional 3D/audio examples and hooks did not compile.' }
    Write-Output 'Commented 3D and centralized music/effect examples, including their call sites, compile when enabled.'
}
finally {
    Remove-Item -LiteralPath $temporary -Recurse -Force
}
