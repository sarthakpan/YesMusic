# YesMusic TV Installer & Live Deployment Tool
# Usage:
#   .\scripts\install-tv.ps1 [TV_IP]

param(
    [string]$TvIp = ""
)

$TizenStudioVersion = '6.1'
$TizenStudio = if ($env:TIZEN_STUDIO) { $env:TIZEN_STUDIO } else { "$env:SystemDrive\tizen-studio" }
$Work = "$env:SystemDrive\yesmusic-installer"
$CertDir = "$Work\certificate"
$Sdb = "$TizenStudio\tools\sdb.exe"
$Tizen = "$TizenStudio\tools\ide\bin\tizen.bat"
$ProjectRoot = "D:\Projects\YesMusic"
$TpkSource = (Get-ChildItem "$ProjectRoot\app\YesMusic\bin\Release\tizen80\org.yesmusic.app-*.tpk" | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
function Fail($text) { throw $text }

function Run($exe) {
    & $exe @args
    if ($LASTEXITCODE -ne 0) { Fail "$(Split-Path -Leaf $exe) failed with exit code $LASTEXITCODE." }
}

function Download($url, $out) {
    & curl.exe -fL --progress-bar -o $out $url
    if ($LASTEXITCODE -ne 0) { Fail "Download failed: $url" }
}

function Setup-Java {
    $script:JavaBin = "$Work\jre\bin"
    if (-not (Test-Path "$JavaBin\java.exe")) {
        Step 'Setting up Java runtime...'
        Download 'https://api.adoptium.net/v3/binary/latest/17/ga/windows/x64/jre/hotspot/normal/eclipse' "$Work\jre.zip"
        Remove-Item -Recurse -Force "$Work\jre" -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force "$Work\jre" | Out-Null
        Run tar.exe -xf "$Work\jre.zip" -C "$Work\jre" --strip-components=1
        Remove-Item "$Work\jre.zip"
    }
    $env:Path = "$JavaBin;$env:Path"
}

function Setup-Tizen {
    if (-not (Test-Path $Tizen)) {
        $installer = "$Work\web-cli_Tizen_Studio_$TizenStudioVersion.exe"
        Step "Downloading Tizen Studio CLI tools..."
        Download "https://download.tizen.org/sdk/Installer/tizen-studio_$TizenStudioVersion/web-cli_Tizen_Studio_${TizenStudioVersion}_windows-64.exe" $installer
        Step "Installing tools into $TizenStudio..."
        Start-Process -FilePath $installer -ArgumentList '--accept-license', $TizenStudio -Wait -NoNewWindow
        Remove-Item $installer
        if (-not (Test-Path $Tizen)) { Fail "Tizen tools did not install into $TizenStudio." }
    }
    if (-not (Test-Path "$TizenStudio\.info\cert-add-on")) {
        Step 'Installing Samsung Certificate Extension...'
        Run "$TizenStudio\package-manager\package-manager-cli.exe" install --accept-license cert-add-on
    }
}

function Connect-TV($ip) {
    if (-not $ip) { Fail "Please provide TV IP address." }
    $script:Target = "${ip}:26101"
    Step "Connecting to TV at $ip:26101..."
    & $Sdb connect $Target | Out-Null
    $pattern = "^$([regex]::Escape($Target))\s+device\s+(\S+)"
    $line = & $Sdb devices | Where-Object { $_ -match $pattern } | Select-Object -First 1
    if ($line -and $line -match $pattern) {
        $script:Device = $Matches[1]
    } else {
        Fail "TV at $ip did not respond. Verify Developer Mode is ON with Host PC IP, TV restarted, and on same Wi-Fi."
    }
    $script:Duid = ((& $Sdb -s $Target shell 0 getduid) -join '').Trim()
    if (-not $Duid) { Fail "Could not retrieve TV DUID." }
    Write-Host "Connected to TV: $Device (DUID: $Duid)" -ForegroundColor Green
}

function Setup-Certificate {
    $duids = @()
    if (Test-Path "$CertDir\distributor.crt") {
        $duids = @(& "$JavaBin\keytool.exe" -printcert -file "$CertDir\distributor.crt" |
            Select-String -AllMatches 'deviceid=([A-Z0-9]+)' | ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value })
    }
    if ($duids -contains $Duid -and (& $Tizen security-profiles list | Select-String -Quiet '\byesmusic\b')) {
        return
    }
    Step 'Generating Samsung Developer Certificate for this TV...'
    $javaSrc = "$ProjectRoot\scripts\SamsungCert.java"
    $plugin = Get-ChildItem "$TizenStudio\tools\certificate-manager\plugins\org.tizen.common.cert_*.jar" | Select-Object -First 1
    Remove-Item -Recurse -Force "$Work\certjar" -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force "$Work\certjar" | Out-Null
    Run tar.exe -xf $plugin.FullName -C "$Work\certjar"
    $slf4j = Get-ChildItem "$TizenStudio\tools\ide\lib-ncli\slf4j-api-*.jar" | Select-Object -First 1
    $cp = (@("$Work\certjar") + (Get-ChildItem "$Work\certjar\lib\*.jar").FullName + $slf4j.FullName) -join ';'
    Run "$JavaBin\java.exe" -cp $cp $javaSrc $CertDir YesMusic ((@($duids) + $Duid) -join ',')
    $pw = (Select-String -Path "$CertDir\passwords.txt" -Pattern '^author=(.*)$').Matches[0].Groups[1].Value
    Run $Tizen security-profiles add -f -n yesmusic -a "$CertDir\author.p12" -p $pw -d "$CertDir\distributor.p12" -dp $pw | Out-Null
}

function Deploy-YesMusic {
    Step "Rebuilding YesMusic..."
    dotnet build "$ProjectRoot\app\YesMusic\YesMusic.csproj" -c Release
    $tpk = "$Work\YesMusic.tpk"
    Copy-Item $TpkSource $tpk -Force
    Step "Signing package with Samsung certificate..."
    Run $Tizen package -t tpk -s yesmusic '--' $tpk | Out-Null
    Step "Installing YesMusic directly onto TV..."
    Run $Tizen install -n YesMusic.tpk -t $Device '--' $Work
    Step "Launching YesMusic on TV..."
    & $Sdb -s $Target shell 0 execute org.yesmusic.app | Out-Null
    Write-Host "`nYesMusic installed and launched on TV successfully!" -ForegroundColor Green
}

try {
    $ErrorActionPreference = 'Stop'
    New-Item -ItemType Directory -Force $Work | Out-Null
    Setup-Java
    Setup-Tizen
    Connect-TV $TvIp
    Setup-Certificate
    Deploy-YesMusic
} catch {
    Write-Host "`n[!] $($_.Exception.Message)" -ForegroundColor Red
}
