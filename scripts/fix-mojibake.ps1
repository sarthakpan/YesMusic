$files = Get-ChildItem -Path "D:\Projects\YesMusic\app\YesMusic" -Recurse -Filter *.cs
foreach ($f in $files) {
    $c = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
    $c = $c.Replace("â—€ â–¶", "Left/Right")
    $c = $c.Replace("â—€", "<")
    $c = $c.Replace("â–¶", ">")
    $c = $c.Replace("â–²â–¼", "Up/Down")
    $c = $c.Replace("â— ", "* ")
    $c = $c.Replace("â€¦", "...")
    $c = $c.Replace("â€¢", "•")
    $c = $c.Replace("Â·", "•")
    $c = $c.Replace("âˆ’", "-")
    $c = $c.Replace("â€“", "-")
    [System.IO.File]::WriteAllText($f.FullName, $c, [System.Text.Encoding]::UTF8)
}
Write-Host "Mojibake cleaned successfully!"
