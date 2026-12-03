[CmdletBinding()]
param(
    [string]$RootPath,
    [string]$OutputDirectory,
    [string]$ArchiveName = "MOPR-Source"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrWhiteSpace($scriptDirectory))
{
    throw "Das Verzeichnis des Exportskripts konnte nicht ermittelt werden."
}

if ([string]::IsNullOrWhiteSpace($RootPath))
{
    $RootPath = $scriptDirectory
}

if ([string]::IsNullOrWhiteSpace($OutputDirectory))
{
    $OutputDirectory = $scriptDirectory
}

if (-not (Test-Path -LiteralPath $RootPath -PathType Container))
{
    throw "Das Wurzelverzeichnis wurde nicht gefunden: $RootPath"
}

if (-not (Test-Path -LiteralPath $OutputDirectory -PathType Container))
{
    throw "Das Ausgabeverzeichnis wurde nicht gefunden: $OutputDirectory"
}

if ([string]::IsNullOrWhiteSpace($ArchiveName))
{
    throw "Der Archivname darf nicht leer sein."
}

if ($ArchiveName.IndexOfAny([System.IO.Path]::GetInvalidFileNameChars()) -ge 0)
{
    throw "Der Archivname enthaelt ungueltige Zeichen: $ArchiveName"
}

$rootPathFull = (Resolve-Path -LiteralPath $RootPath).Path.TrimEnd([char[]]@('\', '/'))
$outputDirectoryFull = (Resolve-Path -LiteralPath $OutputDirectory).Path.TrimEnd([char[]]@('\', '/'))
$outputPath = Join-Path -Path $outputDirectoryFull -ChildPath "$ArchiveName.zip.txt"
$temporaryRoot = Join-Path -Path ([System.IO.Path]::GetTempPath()) -ChildPath "MOPR-SourceExport-$([guid]::NewGuid().ToString('N'))"
$temporaryArchivePath = Join-Path -Path ([System.IO.Path]::GetTempPath()) -ChildPath "MOPR-SourceExport-$([guid]::NewGuid().ToString('N')).zip"

$excludedDirectoryNames = @(
    ".git",
    ".idea",
    ".vs",
    ".vscode",
    "artifacts",
    "BenchmarkDotNet.Artifacts",
    "bin",
    "coverage",
    "coverage-report",
    "node_modules",
    "obj",
    "packages",
    "TestResults"
)

function Get-RelativeExportPath
{
    param([Parameter(Mandatory)][string]$FullPath)
    return $FullPath.Substring($rootPathFull.Length).TrimStart([char[]]@('\', '/'))
}

function Test-IsExcludedPath
{
    param([Parameter(Mandatory)][string]$RelativePath)

    foreach ($pathPart in ($RelativePath -split "[\\/]"))
    {
        if ($excludedDirectoryNames -icontains $pathPart)
        {
            return $true
        }
    }

    return $false
}

function Test-IsExcludedFile
{
    param([Parameter(Mandatory)][System.IO.FileInfo]$File)

    return $File.FullName -ieq $outputPath -or
        $File.Name -ilike "*.zip.txt" -or
        $File.Extension -ieq ".zip" -or
        $File.Extension -ieq ".user"
}

Write-Host "MOPR-Quellcodearchivexport" -ForegroundColor Cyan
Write-Host "Wurzelverzeichnis: $rootPathFull"
Write-Host "Ausgabedatei: $outputPath"

try
{
    New-Item -Path $temporaryRoot -ItemType Directory -Force | Out-Null

    $files = @(
        Get-ChildItem -LiteralPath $rootPathFull -Recurse -File -Force -ErrorAction Stop |
        Where-Object {
            $relativePath = Get-RelativeExportPath -FullPath $_.FullName
            -not (Test-IsExcludedPath -RelativePath $relativePath) -and -not (Test-IsExcludedFile -File $_)
        } |
        Sort-Object { Get-RelativeExportPath -FullPath $_.FullName }
    )

    if ($files.Count -eq 0)
    {
        throw "Im Wurzelverzeichnis wurden keine exportierbaren Dateien gefunden."
    }

    $processedCount = 0

    foreach ($file in $files)
    {
        $processedCount++
        $relativePath = Get-RelativeExportPath -FullPath $file.FullName
        $destinationPath = Join-Path -Path $temporaryRoot -ChildPath $relativePath
        $destinationDirectory = Split-Path -Path $destinationPath -Parent
        $percentComplete = [int](($processedCount / $files.Count) * 100)
        $progressStatus = "{0} von {1}: {2}" -f $processedCount, $files.Count, $relativePath

        Write-Progress -Activity "MOPR-Quellcodearchivexport" -Status $progressStatus -PercentComplete $percentComplete
        if ([string]::IsNullOrWhiteSpace($destinationDirectory))
        {
            throw "Fuer die Datei '$relativePath' konnte kein Zielverzeichnis ermittelt werden."
        }

        New-Item -Path $destinationDirectory -ItemType Directory -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destinationPath -Force
    }

    Write-Progress -Activity "MOPR-Quellcodearchivexport" -Completed
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($temporaryRoot, $temporaryArchivePath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    if (-not (Test-Path -LiteralPath $temporaryArchivePath -PathType Leaf))
    {
        throw "Das temporaere ZIP-Archiv konnte nicht erstellt werden: $temporaryArchivePath"
    }

    if (Test-Path -LiteralPath $outputPath -PathType Leaf)
    {
        Remove-Item -LiteralPath $outputPath -Force
    }

    Move-Item -LiteralPath $temporaryArchivePath -Destination $outputPath -Force
    $outputFile = Get-Item -LiteralPath $outputPath

    Write-Host ""
    Write-Host "Export abgeschlossen." -ForegroundColor Green
    Write-Host "Ausgabedatei: $($outputFile.FullName)"
    Write-Host "Dateigroesse: $($outputFile.Length) Bytes"
    Write-Host "Exportierte Dateien: $($files.Count)"
    Write-Host "Die Datei ist ein echtes ZIP-Archiv mit der Endung .zip.txt." -ForegroundColor Yellow
}
finally
{
    Write-Progress -Activity "MOPR-Quellcodearchivexport" -Completed -ErrorAction SilentlyContinue

    if (Test-Path -LiteralPath $temporaryRoot)
    {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force -ErrorAction SilentlyContinue
    }

    if (Test-Path -LiteralPath $temporaryArchivePath)
    {
        Remove-Item -LiteralPath $temporaryArchivePath -Force -ErrorAction SilentlyContinue
    }
}
