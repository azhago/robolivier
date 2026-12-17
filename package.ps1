$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Copy-Item AppxManifest.xml dist
Add-Type -AssemblyName System.Drawing
foreach($item in @{Logo=50;Tile=150;Small=44}.GetEnumerator()){
    $n=$item.Value
    $bmp=[Drawing.Bitmap]::new($n,$n)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.Clear([Drawing.ColorTranslator]::FromHtml('#102C31'))
    foreach($x in @(0.22,0.6)){
        $g.FillEllipse([Drawing.Brushes]::Aquamarine, [int]($x*$n),[int]($n*.31),[int]($n*.18),[int]($n*.38))
    }
    $bmp.Save("$PSScriptRoot\dist\$($item.Key).png",[Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
}
