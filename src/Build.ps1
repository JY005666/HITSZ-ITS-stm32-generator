param(
    [string]$Output = (Join-Path (Split-Path -Parent $PSScriptRoot) 'ITS-STM32.exe')
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Could not find the .NET Framework C# compiler.'
}

$target = [IO.Path]::GetFullPath($Output)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
$icon = Join-Path $PSScriptRoot 'assets\its-stm32.ico'
$manifest = Join-Path $PSScriptRoot 'App.manifest'
$teamName = Join-Path $PSScriptRoot 'assets\team-name.png'
$archive = Join-Path $PSScriptRoot 'firmware.zip'
$files = @('AssemblyInfo.cs', 'Board.cs', 'PeripheralCode.cs', 'ProjectGenerator.cs', 'GeneratorSession.cs', 'SaveLocation.cs', 'StudioControls.cs',
    'GenerationResultDialog.cs', 'Program.cs') |
    ForEach-Object { Join-Path $PSScriptRoot $_ }
$options = @('/nologo', '/target:winexe', '/optimize+', '/codepage:65001', '/platform:anycpu',
    "/out:$target", "/win32manifest:$manifest", "/win32icon:$icon", "/resource:$icon,its-stm32.ico", "/resource:$archive,firmware.zip",
    "/resource:$teamName,team-name.png",
    '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll', '/reference:System.IO.Compression.dll')
& $compiler @options @files
if ($LASTEXITCODE -ne 0) { throw "The C# compiler exited with code $LASTEXITCODE." }
Get-Item -LiteralPath $target
