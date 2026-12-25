param([string]$AppFolder="app",[switch]$AudioPreview)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path -Parent $PSScriptRoot
$appPath=if([IO.Path]::IsPathRooted($AppFolder)){$AppFolder}else{Join-Path $repoRoot $AppFolder}
$exe=(Resolve-Path -LiteralPath (Join-Path $appPath "Flick.exe")).Path
$dir=Join-Path $env:TEMP ("ConverterTools-QA-"+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$i=0; $pass=New-Object Collections.Generic.List[string]
function Convert-Test([string]$fmt,[string]$file,[bool]$expect=$true) {
 $script:i++
 $report=Join-Path $dir ("case-$i.json")
 & $exe --convert $fmt (Join-Path $dir $file) $dir $report | Out-Null
 $data=Get-Content -Raw -Encoding UTF8 -LiteralPath $report | ConvertFrom-Json
 if([bool]$data.ok -ne $expect){throw "$file -> $fmt expected $expect : $($data.error)"}
 if($expect -and !(Test-Path -LiteralPath $data.output)){throw "Нет результата: $fmt"}
 $pass.Add("$file -> $fmt : $expect")
 return $data.output
}
function Get-Probe([string]$p) {
 $s=& ffprobe -v error -show_entries stream=codec_name,codec_type,width,height,nb_frames -of json -i $p
 if($LASTEXITCODE -ne 0){throw "ffprobe: $p"}
 return ($s | ConvertFrom-Json)
}
function Make-Fixture([string[]]$opts){& ffmpeg -hide_banner -loglevel error -nostdin -n @opts;if($LASTEXITCODE -ne 0){throw "Не удалось создать образец."}}
Push-Location $dir
try {
 Make-Fixture @('-f','lavfi','-i','color=c=0x207C78:s=64x48:r=4:d=1','-frames:v','1','проверка с пробелом.png')
 Make-Fixture @('-f','lavfi','-i','anullsrc=r=44100:cl=mono','-t','0.55','тишина.wav')
 Make-Fixture @('-f','lavfi','-i','testsrc2=s=64x48:r=6:d=1','-f','lavfi','-i','anullsrc=r=44100:cl=mono','-t','1','-c:v','libx264','-pix_fmt','yuv420p','-c:a','aac','clip.mp4')
 Make-Fixture @('-f','lavfi','-i','color=c=gray:s=32x32:r=2:d=3','-an','no audio.mp4')
 $hash=(Get-FileHash -LiteralPath 'проверка с пробелом.png').Hash
 foreach($fmt in 'png','jpg','webp','bmp','tiff','gif','avif'){
   $p=Convert-Test $fmt 'проверка с пробелом.png'; $probe=Get-Probe $p
   if($probe.streams[0].width -ne 64 -or $probe.streams[0].height -ne 48){throw "Геометрия: $fmt"}
 }
 foreach($fmt in 'mp3','wav','flac','m4a','aac','ogg','opus','aiff'){
   $p=Convert-Test $fmt 'тишина.wav'; $probe=Get-Probe $p
   if($probe.streams[0].codec_type -ne 'audio'){throw "Не звуковой файл: $fmt"}
 }
 foreach($fmt in 'mp4','mkv','webm','mov'){
   $p=Convert-Test $fmt 'clip.mp4';$s=(Get-Probe $p).streams
   if($s.Count -ne 2 -or $s[0].codec_type -ne 'video' -or $s[1].codec_type -ne 'audio'){throw "Потоки: $fmt"}
 }
 $p=Convert-Test mp3 'clip.mp4';if((Get-Probe $p).streams[0].codec_type -ne 'audio'){throw 'Не извлечена дорожка'}
 $p=Convert-Test gif 'clip.mp4';if([int](Get-Probe $p).streams[0].nb_frames -lt 2){throw 'GIF не анимирован'}
 $p=Convert-Test webp 'clip.mp4';$w=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($p));if(!$w.Contains('ANIM') -or !$w.Contains('ANMF')){throw 'WebP не анимирован'}
 $null=Convert-Test mp3 'no audio.mp4' $false
 $a=Convert-Test jpg 'проверка с пробелом.png';$b=Convert-Test jpg 'проверка с пробелом.png';if($a -eq $b -or (Get-FileHash -LiteralPath 'проверка с пробелом.png').Hash -ne $hash){throw 'Перезапись'}
 [IO.File]::WriteAllText((Join-Path $dir 'broken.png'),'not an image')
 $null=Convert-Test png 'broken.png' $false
 [IO.File]::WriteAllText((Join-Path $dir 'данные.csv'),"ключ,значение1"+[Environment]::NewLine+'второй,"внутри, запятая"')
 $p=Convert-Test json 'данные.csv';$rows=Get-Content -LiteralPath $p -Raw -Encoding UTF8 | ConvertFrom-Json
 if($rows[1][1] -ne 'внутри, запятая'){throw 'CSV → JSON'}
 $p=Convert-Test tsv (Split-Path -Leaf $p);$t=[IO.File]::ReadAllText($p);if(!$t.Contains([char]9)){throw 'JSON → TSV'}
 $p=Convert-Test csv (Split-Path -Leaf $p)
 $p=Convert-Test gz 'данные.csv';$p=Convert-Test ungzip (Split-Path -Leaf $p);if((Get-FileHash $p).Hash -ne (Get-FileHash (Join-Path $dir 'данные.csv')).Hash){throw 'GZIP не совпал'}
 $p=Convert-Test zip 'данные.csv';Add-Type -AssemblyName System.IO.Compression.FileSystem;$zip=[IO.Compression.ZipFile]::OpenRead($p);try{if($zip.Entries.Count -ne 1 -or $zip.Entries[0].FullName -ne 'данные.csv'){throw 'ZIP неправильный'}}finally{$zip.Dispose()}
 $p=Convert-Test xlsx 'данные.csv';$p=Convert-Test json (Split-Path -Leaf $p);$tab=Get-Content -LiteralPath $p -Raw -Encoding UTF8|ConvertFrom-Json;if($tab[1][1] -ne 'внутри, запятая'){throw 'XLSX roundtrip'}
 $txt=Join-Path $dir 'тихий отчёт.txt';[IO.File]::WriteAllText($txt,('Привет, мир'+[Environment]::NewLine+'Строка 2'))
 $p=Convert-Test docx 'тихий отчёт.txt';$p=Convert-Test txt (Split-Path -Leaf $p);if([IO.File]::ReadAllText($p) -ne [IO.File]::ReadAllText($txt)){throw 'DOCX roundtrip'}
 $p=Convert-Test webp 'clip.gif';$w=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($p));if(!$w.Contains('ANMF')){throw 'GIF→анимированный WebP'}
 $cancel=Start-Process -FilePath $exe -ArgumentList ('--cancel-test "'+(Join-Path $dir 'clip.mp4')+'" "'+$dir+'"') -WindowStyle Hidden -Wait -PassThru;if($cancel.ExitCode -ne 0){throw 'Тест отмены'}
 $ui=Start-Process -FilePath $exe -ArgumentList '--ui-test' -WindowStyle Hidden -Wait -PassThru
 if($ui.ExitCode -ne 0){throw "Тест виджета: $($ui.ExitCode)"}
 $wheel=Start-Process -FilePath $exe -ArgumentList ('--wheel-test "'+(Join-Path $dir 'clip.mp4')+'" "'+(Join-Path $dir 'wheel.png')+'"') -WindowStyle Hidden -Wait -PassThru
 if($wheel.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $dir 'wheel.png'))){throw 'Проверка геометрии кругового меню'}
 $setDir=Join-Path $dir "settings";New-Item -ItemType Directory -Path $setDir|Out-Null
 $settingsTest=Start-Process -FilePath $exe -ArgumentList ('--settings-test "'+$setDir+'"') -WindowStyle Hidden -Wait -PassThru
 if($settingsTest.ExitCode -ne 0){$failure=Join-Path $setDir 'failure.txt';if(Test-Path -LiteralPath $failure){Get-Content -LiteralPath $failure};throw "Settings test failed: $($settingsTest.ExitCode)"}
 $featureDir=Join-Path $dir "features";New-Item -ItemType Directory -Path $featureDir|Out-Null
 $feature=Start-Process -FilePath $exe -ArgumentList ('--feature-test "'+(Join-Path $dir 'проверка с пробелом.png')+'" "'+$featureDir+'"') -WindowStyle Hidden -Wait -PassThru
 if($feature.ExitCode -ne 0){$failure=Join-Path $featureDir 'failure.txt';if(Test-Path -LiteralPath $failure){Get-Content -LiteralPath $failure};throw "Feature test failed: $($feature.ExitCode)"}
 if($AudioPreview){
   Make-Fixture @('-f','lavfi','-i','testsrc2=s=160x120:r=24:d=3','-f','lavfi','-i','sine=frequency=440:sample_rate=48000:duration=3','-af','volume=0.03','-c:v','libx264','-pix_fmt','yuv420p','-c:a','aac','-t','3','preview-tone.mp4')
   foreach($check in '--audio-preview-test','--audio-preview-ui-test'){
     $result=Join-Path $dir ($check.TrimStart('-')+'.json')
     $run=Start-Process -FilePath $exe -ArgumentList ($check+' "'+(Join-Path $dir 'preview-tone.mp4')+'" "'+(Join-Path $dir 'no audio.mp4')+'" "'+$result+'"') -WindowStyle Hidden -Wait -PassThru
     if($run.ExitCode -ne 0){if(Test-Path -LiteralPath $result){Get-Content -LiteralPath $result};throw "Audio preview failed: $check"}
     $pass.Add("$check : True")
   }
   Make-Fixture @('-f','lavfi','-i','sine=frequency=550:sample_rate=48000:duration=3','-af','volume=0.03','-c:a','pcm_s16le','preview-gain.wav')
   $gainDir=Join-Path $dir 'gain-preview';New-Item -ItemType Directory -Path $gainDir|Out-Null
   $run=Start-Process -FilePath $exe -ArgumentList ('--gain-ui-test "'+(Join-Path $dir 'preview-tone.mp4')+'" "'+(Join-Path $dir 'preview-gain.wav')+'" "'+$gainDir+'"') -WindowStyle Hidden -Wait -PassThru
   if($run.ExitCode -ne 0){$failure=Join-Path $gainDir 'gain-check.json';if(Test-Path -LiteralPath $failure){Get-Content -LiteralPath $failure};throw "Gain preview failed: $($run.ExitCode)"}
   $pass.Add("--gain-ui-test : True")
 }
 if(Get-ChildItem -LiteralPath $dir -Filter '.ct-*'){throw 'Остались временные файлы'}
 [pscustomobject]@{ok=$true;cases=$pass.Count;headless_ui=$true;qa_dir=$dir;formats=@($pass)} | ConvertTo-Json -Depth 3
}finally{Pop-Location}





