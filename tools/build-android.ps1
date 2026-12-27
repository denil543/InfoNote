param([switch]$Debug)
# Builds InfoNote for Android (APK) and copies it to dist\InfoNote-android.apk.
# Requires: .NET SDK with the android workload, JDK 21, Android SDK (platform 36+).
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

# 1. JDK
if (-not $env:JAVA_HOME -or -not (Test-Path (Join-Path $env:JAVA_HOME 'bin\java.exe'))) {
    $jdk = Get-ChildItem 'C:\Program Files\Android\openjdk' -Directory -Filter 'jdk-*' -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending | Select-Object -First 1
    if ($jdk) { $env:JAVA_HOME = $jdk.FullName } else { throw 'JDK not found. Set JAVA_HOME.' }
}
"JAVA_HOME = $env:JAVA_HOME"

# 2. Android SDK
$sdk = $env:ANDROID_HOME
if (-not $sdk -or -not (Test-Path $sdk)) {
    $candidates = @('C:\Program Files (x86)\Android\android-sdk', (Join-Path $env:LOCALAPPDATA 'Android\Sdk'))
    $sdk = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $sdk) { throw 'Android SDK not found. Set ANDROID_HOME.' }
"Android SDK = $sdk"

# 3. aapt2 does not support non-ASCII paths, so build through an ASCII junction in %TEMP%.
$link = Join-Path $env:TEMP 'infonote-android-build'
if (Test-Path $link) { cmd /c rmdir "$link" | Out-Null }
cmd /c mklink /J "$link" "$root" | Out-Null
$out = Join-Path $env:TEMP 'infonote-android-publish'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

try {
    $configuration = if ($Debug) { 'Debug' } else { 'Release' }
    $projAscii = Join-Path $link 'src\InfoNote\InfoNote.csproj'
    $dotnetArgs = @(
        'publish', $projAscii, '-f', 'net11.0-android', '-c', $configuration,
        "-p:AndroidSdkDirectory=$sdk", '-p:AndroidPackageFormat=apk', '-o', $out, '-v', 'minimal', '-nologo'
    )
    if (-not $Debug) {
        # Release APK is signed with the standard Android debug key so it can be installed on a phone right away.
        $keystore = Join-Path $env:LOCALAPPDATA 'Xamarin\Mono for Android\debug.keystore'
        if (Test-Path $keystore) {
            $dotnetArgs += '-p:AndroidKeyStore=true'
            $dotnetArgs += "-p:AndroidSigningKeyStore=$keystore"
            $dotnetArgs += '-p:AndroidSigningKeyAlias=androiddebugkey'
            $dotnetArgs += '-p:AndroidSigningKeyPass=pass:android'
            $dotnetArgs += '-p:AndroidSigningStorePass=pass:android'
        } else {
            Write-Warning 'debug.keystore not found - APK will be unsigned. Set AndroidSigningKeyStore manually.'
        }
    }

    & dotnet @dotnetArgs
    if ($LASTEXITCODE -ne 0) { throw "Android build failed ($LASTEXITCODE)" }

    $apk = Get-ChildItem $out -Filter '*-Signed.apk' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $apk) { $apk = Get-ChildItem $out -Filter '*.apk' | Select-Object -First 1 }
    $target = Join-Path $dist 'InfoNote-android.apk'
    Copy-Item $apk.FullName $target -Force
    "APK: $target ($([math]::Round($apk.Length / 1MB, 1)) MB)"
} finally {
    if (Test-Path $link) { cmd /c rmdir "$link" | Out-Null }
}
