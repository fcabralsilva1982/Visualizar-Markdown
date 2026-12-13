$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$workDir = Join-Path $root "work\tests"
$library = Join-Path $workDir "MarkdownViewer.dll"
$testExe = Join-Path $workDir "MarkdownTests.exe"
$compiler = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (!(Test-Path $compiler)) {
    $compiler = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

if (!(Test-Path $compiler)) {
    throw "Compilador C# do .NET Framework nao encontrado."
}

New-Item -ItemType Directory -Force -Path $workDir | Out-Null

& $compiler /nologo /target:library /out:$library /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $root "src\MarkdownViewer.cs") (Join-Path $root "src\MarkdownDocument.cs") (Join-Path $root "src\Properties\AssemblyInfo.cs")
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar a biblioteca para testes." }

& $compiler /nologo /target:exe /out:$testExe /reference:$library /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $root "tests\MarkdownTests.cs")
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar os testes." }

& $testExe
if ($LASTEXITCODE -ne 0) { throw "Testes falharam." }
