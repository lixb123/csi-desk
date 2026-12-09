#Requires -Version 7
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'

foreach ($guide in 'README.md', 'README.en.md') {
    $english = $guide -eq 'README.en.md'
    $lang = if ($english) { 'en' } else { 'zh-CN' }
    $title = if ($english) { 'CSI Desk | User guide' } else { 'CSI Desk | 中文使用说明' }
    $body = (ConvertFrom-Markdown -LiteralPath (Join-Path $Directory $guide)).Html
    $body = $body.Replace('href="README.md"', 'href="README.html"').Replace('href="README.en.md"', 'href="README.en.html"')
    $html = @"
<!doctype html>
<html lang="$lang"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>$title</title><style>
body{max-width:64rem;margin:auto;padding:1rem 1.5rem 4rem;font:1rem/1.6 system-ui,sans-serif;color:#172c30}
img{max-width:100%;height:auto} details{margin:.7rem 0} summary{cursor:pointer;font-weight:600}
a{color:#075f60} table{border-collapse:collapse} th,td{padding:.4rem .6rem;border:1px solid #bacccc;text-align:left}
code{overflow-wrap:anywhere}
</style></head><body><main>$body</main></body></html>
"@
    $output = Join-Path $Directory ([IO.Path]::ChangeExtension($guide, '.html'))
    [IO.File]::WriteAllText($output, $html, [Text.UTF8Encoding]::new($false))
}
