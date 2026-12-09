param(
    [string]$ProjectRoot = (Join-Path $PSScriptRoot '../..'),
    [string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor',
    [string]$AvdHome = (Join-Path $env:USERPROFILE '.android/avd'),
    [string]$AndroidStudioSdkPath = (Join-Path $env:LOCALAPPDATA 'Android/Sdk')
)

# Fixed non-Scene inputs only. Never invokes Unity, SDK executables or a device.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'FeatureConfiguration.Validation.ps1')
$ProjectRoot = [IO.Path]::GetFullPath($ProjectRoot)
$errors = [Collections.Generic.List[object]]::new()
$observed = [ordered]@{}
function Read-Text([string]$Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { Stop-Configuration 'MissingInput' $Path }
    if (([IO.FileInfo]::new($Path)).Length -gt 4194304) { Stop-Configuration 'InputTooLarge' $Path }
    return ([Text.UTF8Encoding]::new($false,$true)).GetString([IO.File]::ReadAllBytes($Path))
}
function Read-Value([string]$Text, [string]$Pattern, [string]$Field) {
    $matches = [regex]::Matches($Text,$Pattern)
    if ($matches.Count -ne 1) { Stop-Configuration 'MissingOrDuplicateField' $Field }
    return $matches[0].Groups[1].Value.Trim()
}
function Read-Property([string]$Text, [string]$Name) {
    return Read-Value $Text ('(?m)^'+[regex]::Escape($Name)+'\s*=\s*([^\r\n]*)\r?$') $Name
}
function Assert-Equal($Actual, $Expected, [string]$Field) {
    if ([string]$Actual -cne [string]$Expected) { Stop-Configuration 'UnexpectedValue' $Field }
}
function Inside-Path([string]$Root, [string]$Relative) {
    $fullRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    $target = [IO.Path]::GetFullPath((Join-Path $fullRoot $Relative))
    if ([IO.Path]::IsPathRooted($Relative) -or !$target.StartsWith($fullRoot,[StringComparison]::OrdinalIgnoreCase)) { Stop-Configuration 'InvalidRelativePath' $Relative }
    return $target
}
try {
    $profile = Read-ConfigurationFile (Join-Path $ProjectRoot 'Tools/Validation/AndroidPreparation.json')
    Assert-ConfigurationFields $profile 'profile' @('schemaVersion','editorVersion','androidApplicationId','settings','androidScriptingBackend','packages','sdk','avd','runtime')
    if ($profile.schemaVersion -isnot [int] -or $profile.schemaVersion -ne 1) { Stop-Configuration 'UnsupportedProfile' 'schemaVersion' }
    Assert-Equal $profile.editorVersion '6000.3.5f2' 'profile.editorVersion'
    Assert-ConfigurationFields $profile.settings 'settings' @('defaultScreenOrientation','allowedAutorotateToPortrait','allowedAutorotateToPortraitUpsideDown','allowedAutorotateToLandscapeRight','allowedAutorotateToLandscapeLeft','AndroidMinSdkVersion','AndroidTargetSdkVersion','AndroidTargetArchitectures','AndroidAllowedArchitectures','androidApplicationEntry','activeInputHandler','androidRenderOutsideSafeArea','androidUseCustomKeystore')
    Assert-ConfigurationFields $profile.packages 'packages' @('com.unity.inputsystem','com.unity.render-pipelines.universal')
    Assert-ConfigurationFields $profile.sdk 'sdk' @('targetPlatform','buildTools','commandLineTools','platformTools','ndk','java')
    Assert-ConfigurationFields $profile.avd 'avd' @('config','id','abi','image')
    Assert-ConfigurationFields $profile.runtime 'runtime' @('artifact','developmentBuild','route')
    Assert-Equal $profile.runtime.artifact 'APK' 'runtime.artifact'
    if ($profile.runtime.developmentBuild -isnot [bool] -or $profile.runtime.developmentBuild) { Stop-Configuration 'InvalidBuildIntent' 'runtime.developmentBuild' }
    if ($profile.androidApplicationId -isnot [string] -or $profile.androidApplicationId -cnotmatch '\A[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z][A-Za-z0-9_]*)+\z') { Stop-Configuration 'InvalidApplicationId' 'profile.androidApplicationId' }
    if ($profile.androidScriptingBackend -isnot [int]) { Stop-Configuration 'InvalidProfileValue' 'androidScriptingBackend' }
    foreach ($name in @('buildTools','commandLineTools','platformTools','ndk','java')) {
        if ($profile.sdk.$name -isnot [string] -or $profile.sdk.$name -cnotmatch '\A[0-9]+(?:\.[0-9]+)*(?:\+[0-9]+)?\z') { Stop-Configuration 'InvalidProfileValue' ('sdk.'+$name) }
    }
    if ($profile.sdk.targetPlatform -cnotmatch '\Aandroid-[0-9]+\z') { Stop-Configuration 'InvalidProfileValue' 'sdk.targetPlatform' }
    $version = Read-Text (Join-Path $ProjectRoot 'ProjectSettings/ProjectVersion.txt')
    Assert-Equal (Read-Value $version '(?m)^m_EditorVersion: ([^\r\n]+)\r?$' 'm_EditorVersion') $profile.editorVersion 'm_EditorVersion'
    $settings = Read-Text (Join-Path $ProjectRoot 'ProjectSettings/ProjectSettings.asset')
    foreach ($property in $profile.settings.PSObject.Properties) {
        if ($property.Value -isnot [int]) { Stop-Configuration 'InvalidProfileValue' ('settings.'+$property.Name) }
        $actual = Read-Value $settings ('(?m)^  '+[regex]::Escape($property.Name)+': ([^\r\n]*)\r?$') $property.Name
        Assert-Equal $actual $property.Value $property.Name
    }
    foreach ($mapName in @('applicationIdentifier','scriptingBackend')) {
        $block = Read-Value $settings ('(?m)^  '+$mapName+':\r?\n((?:    [^\r\n]*\r?\n)*)') $mapName
        # Read-Value trims the map's first indentation; preserve lines for anchored Android lookup.
        $android = Read-Value $block '(?m)^\s*Android: ([^\r\n]+)\r?$' ($mapName+'.Android')
        $expected = if ($mapName -eq 'applicationIdentifier') { $profile.androidApplicationId } else { $profile.androidScriptingBackend }
        Assert-Equal $android $expected ($mapName+'.Android')
    }
    $manifest = Read-ConfigurationFile (Join-Path $ProjectRoot 'Packages/manifest.json')
    $lock = Read-ConfigurationFile (Join-Path $ProjectRoot 'Packages/packages-lock.json')
    foreach ($package in $profile.packages.PSObject.Properties) {
        Assert-Equal $manifest.dependencies.($package.Name) $package.Value ('manifest.'+$package.Name)
        Assert-Equal $lock.dependencies.($package.Name).version $package.Value ('lock.'+$package.Name)
    }
    $androidRoot = Join-Path $UnityEditorPath 'Data/PlaybackEngines/AndroidPlayer'
    foreach ($relative in @(('SDK/platforms/'+$profile.sdk.targetPlatform+'/android.jar'),
        ('SDK/build-tools/'+$profile.sdk.buildTools+'/aapt2.exe'),'SDK/platform-tools/adb.exe',
        ('SDK/cmdline-tools/'+$profile.sdk.commandLineTools+'/bin/sdkmanager.bat'),
        'NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang.exe','OpenJDK/bin/java.exe',
        'Variations/il2cpp/Release/Libs/arm64-v8a/libunity.so')) {
        if (!(Test-Path -LiteralPath (Inside-Path $androidRoot $relative) -PathType Leaf)) { Stop-Configuration 'MissingToolchainFile' $relative }
    }
    foreach ($pair in @(@(('SDK/build-tools/'+$profile.sdk.buildTools+'/source.properties'),$profile.sdk.buildTools),
        @(('SDK/cmdline-tools/'+$profile.sdk.commandLineTools+'/source.properties'),$profile.sdk.commandLineTools),
        @('SDK/platform-tools/source.properties',$profile.sdk.platformTools),@('NDK/source.properties',$profile.sdk.ndk))) {
        Assert-Equal (Read-Property (Read-Text (Inside-Path $androidRoot $pair[0])) 'Pkg.Revision') $pair[1] $pair[0]
    }
    $java = Read-Property (Read-Text (Join-Path $androidRoot 'OpenJDK/release')) 'JAVA_RUNTIME_VERSION'
    Assert-Equal $java ('"'+$profile.sdk.java+'"') 'JAVA_RUNTIME_VERSION'
    $avd = Read-Text (Inside-Path $AvdHome $profile.avd.config)
    Assert-Equal (Read-Property $avd 'AvdId') $profile.avd.id 'AvdId'
    Assert-Equal (Read-Property $avd 'abi.type') $profile.avd.abi 'abi.type'
    Assert-Equal ((Read-Property $avd 'image.sysdir.1').Replace('\','/')) $profile.avd.image 'image.sysdir.1'
    $imageRoot = Inside-Path $AndroidStudioSdkPath $profile.avd.image
    $image = Read-Text (Join-Path $imageRoot 'build.prop')
    $abis = (Read-Property $image 'ro.system.product.cpu.abilist').Split(',')
    if ('arm64-v8a' -cnotin $abis) { Stop-Configuration 'MissingArmTranslation' 'ro.system.product.cpu.abilist' }
    Assert-Equal (Read-Property $image 'ro.dalvik.vm.native.bridge') 'libndk_translation.so' 'ro.dalvik.vm.native.bridge'
    Assert-Equal (Read-Property $image 'ro.enable.native.bridge.exec') '1' 'ro.enable.native.bridge.exec'
    $observed['ConfiguredImageApi'] = Read-Property $image 'ro.build.version.sdk'
    $observed['ConfiguredAbiList'] = $abis
    $observed['ApplicationId'] = $profile.androidApplicationId
    $observed['EditorVersion'] = $profile.editorVersion
} catch {
    $failure = $_.Exception
    $code = if ($failure.Data.Contains('Code')) { $failure.Data['Code'] } else { 'InputReadFailure' }
    $field = if ($failure.Data.Contains('Field')) { $failure.Data['Field'] } else { 'inputs' }
    $errors.Add([pscustomobject]@{Code=$code;Field=$field;Message=$failure.Message})
}
[pscustomobject]@{Errors=@($errors.ToArray());Observed=$observed;StaticInputsReady=($errors.Count -eq 0);
    RuntimeCompatibility='Unverified';BuildOptions='APK/Development-off intent only; actual Editor Build Profile not inspected';
    Scope='Pinned6000.3.5f2 scalar/map profile, tool/file metadata and configured AVD native bridge. No Scene, Unity/compiler/SDK/adb/emulator/build/NUnit execution.'} | ConvertTo-Json -Depth 7
if ($errors.Count) { exit 1 }
