$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root "src\windows\TwentyTwentyTwentyEyeReminder.cs"
$output = Join-Path $root "TwentyTwentyTwentyEyeReminder.exe"
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

& $compiler `
  /nologo `
  /target:winexe `
  /optimize+ `
  /platform:anycpu `
  /out:$output `
  /reference:System.dll `
  /reference:System.Windows.Forms.dll `
  /reference:System.Drawing.dll `
  $source

Write-Host "Built $output"

