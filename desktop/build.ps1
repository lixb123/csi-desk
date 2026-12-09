# Build on x64 Windows with MinGW-w64 g++ and the .NET Framework 4.x compiler.
param([string]$OutputDirectory=(Join-Path $PSScriptRoot 'dist/ESPectre-CSI-Trends-Windows-x64'),[string]$FirmwareDirectory=(Join-Path $PSScriptRoot '../build/firmware'))
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$cache=Join-Path $env:LOCALAPPDATA 'ESPectreBuildCache'
$ver='1.0.3537.50'
$pkg=Join-Path $cache $ver
$bin=$OutputDirectory
New-Item -Path $cache,$bin -ItemType Directory -Force | Out-Null
if(!(Test-Path "$pkg\lib\net462/Microsoft.Web.WebView2.Core.dll")){
    $zip=Join-Path $cache "webview2-$ver.zip"
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$ver/microsoft.web.webview2.$ver.nupkg" -OutFile $zip
    Expand-Archive $zip $pkg -Force
}
$core=Join-Path $repo 'src/cpp/core'
$impl= 'high_accuracy_detector','base_detector','filters','filtered_turbulence_ring','espectre_log','temporal_csi_sampler' | ForEach-Object { Join-Path $core "$_.cpp" }
$dll=Join-Path $cache 'features.dll'
& g++ -DCSI_DESK_FEATURES -std=c++17 -O2 -shared -static -s '-DM_PI=3.14159265358979323846' "-I$core" "$PSScriptRoot/feature_bridge.cpp" @impl -o $dll
if($LASTEXITCODE){throw 'Native feature build failed'}
function Read-Text($p){[IO.File]::ReadAllText($p)}
$upstream=Read-Text "$repo/docs/web/assets/js/csi-tool.js"
$a=$upstream.IndexOf('    function rawCsiStatus(')
$b=$upstream.IndexOf('    function rawCsiCounter(')
$c=$upstream.IndexOf('    function rawCsiAppend(')
if($a -lt 0 -or $b -le $a -or $c -le $b){throw 'Review the updated upstream renderer before packaging'}
$renderer=$upstream.Substring(0,$a)+$upstream.Substring($b,$c-$b)
$renderer=$renderer.Replace('context.fillText(','plotText(context, ').Replace('rawCsiMarkReady();','measureRecord(view,record);')
$renderer=$renderer.Replace('return canvas && context ? { canvas, context } : null;','return canvas && context ? { canvas: { width: canvas.clientWidth, height: canvas.clientHeight }, context } : null;')
$assets=@((Read-Text "$repo/docs/web/assets/js/espectre-direct.js"),$renderer,(Read-Text "$PSScriptRoot/metrics.js"),(Read-Text "$PSScriptRoot/archive.js"),(Read-Text "$PSScriptRoot/trends.js"),(Read-Text "$PSScriptRoot/desktop.js"))
$html=(Read-Text "$PSScriptRoot/window.html").Replace('<!--SCRIPTS-->',(($assets | ForEach-Object {"<script>$_</script>"}) -join [Environment]::NewLine))
$htmlPath=Join-Path $cache 'desktop.html'
[IO.File]::WriteAllText($htmlPath,$html,(New-Object Text.UTF8Encoding($false)))
$libs="$pkg\lib\net462"
$resources=@("/resource:$htmlPath,desktop.html","/resource:$dll,features.dll","/resource:$pkg\runtimes\win-x64\native\WebView2Loader.dll,WebView2Loader.dll","/resource:$pkg\LICENSE.txt,WebView2-LICENSE.txt","/resource:$pkg\NOTICE.txt,WebView2-NOTICE.txt","/resource:$repo\LICENSE,ESPectre-LICENSE.txt")
$toolzip=Join-Path $cache 'official-esptool.zip'
$toolhash='F68A8F7728ADFC59CD60F9424928199E76EAC66372C7BDC23898AA32753A437A'
if(!(Test-Path $toolzip) -or (Get-FileHash $toolzip).Hash -ne $toolhash){
    Invoke-WebRequest -Uri 'https://github.com/espressif/esptool/releases/download/v5.1.0/esptool-v5.1.0-windows-amd64.zip' -OutFile $toolzip
}
if((Get-FileHash $toolzip).Hash -ne $toolhash){throw 'Unexpected esptool release digest'}
& tar -xf $toolzip -C $cache esptool-windows-amd64/esptool.exe esptool-windows-amd64/LICENSE
if($LASTEXITCODE){throw 'Failed to unpack esptool'}
$toolDir=Join-Path $cache 'esptool-windows-amd64'
$resources+="/resource:$toolDir/esptool.exe,esptool.exe"
$resources+="/resource:$toolDir/LICENSE,esptool-LICENSE.txt"
foreach($name in 'Microsoft.Web.WebView2.WinForms','Microsoft.Web.WebView2.Core'){
    $resources+="/reference:$libs\$name.dll"
    $resources+="/resource:$libs\$name.dll,$name.dll"
}
$out=Join-Path $bin 'ESPectre-CSI.exe'
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$out" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll @resources "$PSScriptRoot\Desktop.cs" "$PSScriptRoot\SerialDiscovery.cs" "$PSScriptRoot\SessionArchive.cs" "$PSScriptRoot\Firmware.cs" "$PSScriptRoot\WifiDialog.cs"
if($LASTEXITCODE){throw 'Desktop build failed'}
$sample=Join-Path $bin 'firmware/ESP32-S3'
foreach($name in 'flasher_args.json','bootloader/bootloader.bin','partition_table/partition-table.bin','ota_data_initial.bin','espectre-native.bin'){
    $dest=Join-Path $sample $name
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    Copy-Item -LiteralPath (Join-Path $FirmwareDirectory $name) -Destination $dest
}
Expand-Archive -LiteralPath (Join-Path $PSScriptRoot 'samples/CSI-Desk-Replay-Sample-v1.zip') -DestinationPath $bin -Force
foreach($guide in 'README.md','README.en.md'){
    $markdown=Read-Text (Join-Path $PSScriptRoot $guide)
    foreach($match in [regex]::Matches($markdown,'!\[[^\]]*\]\(\.\./docs/(images/(?:en/)?[a-z0-9-]+\.png)\)')){
        $relative=$match.Groups[1].Value
        $dest=Join-Path $bin $relative
        New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
        Copy-Item -LiteralPath (Join-Path "$repo/docs" $relative) -Destination $dest
    }
    $markdown=$markdown.Replace('](../docs/images/','](images/')
    [IO.File]::WriteAllText((Join-Path $bin $guide),$markdown,[Text.UTF8Encoding]::new($true))
}
if($PSVersionTable.PSVersion.Major -ge 7){
    & "$PSScriptRoot/build-guide-html.ps1" $bin
}elseif(Get-Command pwsh -ErrorAction SilentlyContinue){
    & pwsh -NoProfile -File "$PSScriptRoot/build-guide-html.ps1" $bin
    if($LASTEXITCODE){throw 'Offline HTML guide build failed'}
}else{
    Write-Warning 'Illustrated Markdown guides are ready. Use PowerShell 7 to also generate the double-clickable HTML guides.'
}
Copy-Item -LiteralPath "$toolDir/LICENSE" -Destination (Join-Path $bin 'esptool-LICENSE.txt')
Copy-Item -LiteralPath "$repo/LICENSE" -Destination (Join-Path $bin 'ESPectre-LICENSE.txt')
Get-Item -LiteralPath $out | Select-Object FullName,Length
