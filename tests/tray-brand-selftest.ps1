param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop';Add-Type -AssemblyName System.Drawing;New-Item -ItemType Directory -Force $OutputDir|Out-Null
$assembly=[Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($Executable));$type=$assembly.GetType('ClaudeCodeWorkbench.BrandIcons');$flags=[Reflection.BindingFlags]'Static,NonPublic,Public';$method=$type.GetMethod('CreateTrayIcon',$flags,$null,[type[]]@([bool]),$null)
$rows=@();foreach($dark in @($true,$false)){
 $icon=$method.Invoke($null,@($dark));try{$image=$icon.ToBitmap();try{
  if($image.GetPixel(0,0).A-ne0){throw 'Tray icon has an opaque rectangular background'}
  $ink=0;$luma=0;for($y=0;$y-lt$image.Height;$y++){for($x=0;$x-lt$image.Width;$x++){$p=$image.GetPixel($x,$y);if($p.A-gt128){$ink++;$luma+=$p.R}}};if($ink-lt120){throw 'Tray mark is not readable'};$average=$luma/$ink;if($dark-and$average-lt200-or-not$dark-and$average-gt70){throw 'Taskbar contrast mapping failed'}
  foreach($size in @(16,24,32)){$preview=[Drawing.Bitmap]::new($size,$size);$graphics=[Drawing.Graphics]::FromImage($preview);try{$graphics.Clear($(if($dark){[Drawing.Color]::FromArgb(30,30,32)}else{[Drawing.Color]::FromArgb(243,243,245)}));$graphics.DrawImage($image,[Drawing.Rectangle]::new(0,0,$size,$size));$preview.Save((Join-Path ([IO.Path]::GetFullPath($OutputDir)) ('tray-'+$(if($dark){'dark'}else{'light'})+'-'+$size+'.png')))}finally{$graphics.Dispose();$preview.Dispose()}}
  $rows+=@{darkTaskbar=$dark;foregroundPixels=$ink;foregroundLuma=$average;transparentCorners=$true}
 }finally{$image.Dispose()}}finally{$icon.Dispose()}
}
@{state='passed';candidateSha256=(Get-FileHash $Executable).Hash;themes=$rows}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $OutputDir 'summary.json') -Encoding utf8
Write-Output 'PASS transparent tray icon, separate light/dark ink and 16/24/32 pixel previews'
