param([string]$ProjectRoot=(Join-Path $PSScriptRoot '../..'))
$ErrorActionPreference='Stop'
$ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
$temporaryRoot=Join-Path $ProjectRoot ('.utmp/AndroidPreparation-'+[Guid]::NewGuid().ToString('N'))
$utf8=[Text.UTF8Encoding]::new($false)
$results=[Collections.Generic.List[object]]::new()
$errors=[Collections.Generic.List[string]]::new()
$protected=@('ProjectSettings/ProjectSettings.asset','Tools/Validation/AndroidPreparation.json',
    'Tools/Validation/Test-AndroidPreparation.ps1','Tools/Validation/Test-AndroidPreparationTools.ps1',
    'Tools/Validation/FeatureConfiguration.Validation.ps1')
$hashes=@{}
foreach($path in $protected) {$hashes[$path]=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $path) -Algorithm SHA256).Hash}
function Write-File([string]$Root,[string]$Relative,[string]$Text) {
    $target=Join-Path $Root $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null
    [IO.File]::WriteAllText($target,$Text,$utf8)
}
function Digest([string]$Root) {
    return (@(Get-ChildItem -LiteralPath $Root -Recurse -File | Sort-Object FullName | ForEach-Object {
        $_.FullName.Substring($Root.Length)+':'+(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }) -join '|')
}
$cases=@(
    @{Name='Valid';Code=''}, @{Name='Orientation';Code='UnexpectedValue';Field='defaultScreenOrientation'},
    @{Name='Rotation';Code='UnexpectedValue';Field='allowedAutorotateToLandscapeLeft'},
    @{Name='TargetSdk';Code='UnexpectedValue';Field='AndroidTargetSdkVersion'},
    @{Name='MinimumSdk';Code='UnexpectedValue';Field='AndroidMinSdkVersion'},
    @{Name='Architecture';Code='UnexpectedValue';Field='AndroidTargetArchitectures'},
    @{Name='Backend';Code='UnexpectedValue';Field='scriptingBackend.Android'},
    @{Name='ApplicationId';Code='UnexpectedValue';Field='applicationIdentifier.Android'},
    @{Name='MissingApplicationId';Code='MissingOrDuplicateField';Field='applicationIdentifier.Android'},
    @{Name='DuplicateScalar';Code='MissingOrDuplicateField';Field='defaultScreenOrientation'},
    @{Name='MissingTool';Code='MissingToolchainFile';Field='SDK/platform-tools/adb.exe'},
    @{Name='MissingPlatform';Code='MissingToolchainFile';Field='SDK/platforms/android-36/android.jar'},
    @{Name='NdkVersion';Code='UnexpectedValue';Field='NDK/source.properties'},
    @{Name='JdkVersion';Code='UnexpectedValue';Field='JAVA_RUNTIME_VERSION'},
    @{Name='EditorVersion';Code='UnexpectedValue';Field='m_EditorVersion'},
    @{Name='PackageVersion';Code='UnexpectedValue';Field='manifest.com.unity.inputsystem'},
    @{Name='LockVersion';Code='UnexpectedValue';Field='lock.com.unity.inputsystem'},
    @{Name='MissingArmAbi';Code='MissingArmTranslation';Field='ro.system.product.cpu.abilist'},
    @{Name='NoBridge';Code='UnexpectedValue';Field='ro.dalvik.vm.native.bridge'},
    @{Name='NoBridgeExec';Code='UnexpectedValue';Field='ro.enable.native.bridge.exec'},
    @{Name='AvdAbi';Code='UnexpectedValue';Field='abi.type'},
    @{Name='StringSchema';Code='UnsupportedProfile';Field='schemaVersion'},
    @{Name='StringSetting';Code='InvalidProfileValue';Field='settings.defaultScreenOrientation'},
    @{Name='DuplicateJson';Code='DuplicateJsonProperty'},
    @{Name='DevelopmentIntent';Code='InvalidBuildIntent';Field='runtime.developmentBuild'},
    @{Name='ImageTraversal';Code='InvalidRelativePath'}
)
try {
    foreach($case in $cases) {
        $caseRoot=Join-Path $temporaryRoot $case.Name
        $profile=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'Tools/Validation/AndroidPreparation.json')) | ConvertFrom-Json
        $settings=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'ProjectSettings/ProjectSettings.asset'))
        switch($case.Name) {
            'Orientation' {$settings=$settings.Replace('defaultScreenOrientation: 0','defaultScreenOrientation: 4')}
            'Rotation' {$settings=$settings.Replace('allowedAutorotateToLandscapeLeft: 0','allowedAutorotateToLandscapeLeft: 1')}
            'TargetSdk' {$settings=$settings.Replace('AndroidTargetSdkVersion: 36','AndroidTargetSdkVersion: 35')}
            'MinimumSdk' {$settings=$settings.Replace('AndroidMinSdkVersion: 25','AndroidMinSdkVersion: 24')}
            'Architecture' {$settings=$settings.Replace('AndroidTargetArchitectures: 2','AndroidTargetArchitectures: 8')}
            'Backend' {$settings=$settings.Replace("scriptingBackend:`n    Android: 1","scriptingBackend:`n    Android: 0").Replace("scriptingBackend:`r`n    Android: 1","scriptingBackend:`r`n    Android: 0")}
            'ApplicationId' {$settings=$settings.Replace('Android: com.morakmorak.prototype.game0003','Android: com.other.app')}
            'MissingApplicationId' {$settings=$settings.Replace('    Android: com.morakmorak.prototype.game0003','')}
            'DuplicateScalar' {$settings += "`n  defaultScreenOrientation: 0`n"}
            'StringSchema' {$profile.schemaVersion='1'}
            'StringSetting' {$profile.settings.defaultScreenOrientation='0'}
            'DevelopmentIntent' {$profile.runtime.developmentBuild=$true}
            'ImageTraversal' {$profile.avd.image='../escaped/'}
        }
        $profileText=$profile | ConvertTo-Json -Depth 8
        if($case.Name -eq 'DuplicateJson') {$profileText=$profileText.Replace('"schemaVersion":','"schemaVersion": 1, "schemaVersion":')}
        Write-File $caseRoot 'Tools/Validation/AndroidPreparation.json' $profileText
        Write-File $caseRoot 'ProjectSettings/ProjectSettings.asset' $settings
        $version=if($case.Name -eq 'EditorVersion') {'6000.4.10f1'}else{'6000.3.5f2'}
        Write-File $caseRoot 'ProjectSettings/ProjectVersion.txt' ('m_EditorVersion: '+$version+"`n")
        $packageVersion=if($case.Name -eq 'PackageVersion') {'1.16.0'}else{'1.17.0'}
        Write-File $caseRoot 'Packages/manifest.json' ('{"dependencies":{"com.unity.inputsystem":"'+$packageVersion+'","com.unity.render-pipelines.universal":"17.3.0"}}')
        $lockVersion=if($case.Name -eq 'LockVersion') {'1.16.0'}else{'1.17.0'}
        Write-File $caseRoot 'Packages/packages-lock.json' ('{"dependencies":{"com.unity.inputsystem":{"version":"'+$lockVersion+'"},"com.unity.render-pipelines.universal":{"version":"17.3.0"}}}')
        $android='Editor/Data/PlaybackEngines/AndroidPlayer/'
        foreach($relative in @('SDK/platforms/android-36/android.jar','SDK/build-tools/36.0.0/aapt2.exe',
            'SDK/platform-tools/adb.exe','SDK/cmdline-tools/16.0/bin/sdkmanager.bat',
            'NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang.exe','OpenJDK/bin/java.exe',
            'Variations/il2cpp/Release/Libs/arm64-v8a/libunity.so')) {Write-File $caseRoot ($android+$relative) 'Fixture only; never execute'}
        if($case.Name -eq 'MissingTool') {Remove-Item -LiteralPath (Join-Path $caseRoot ($android+'SDK/platform-tools/adb.exe'))}
        if($case.Name -eq 'MissingPlatform') {Remove-Item -LiteralPath (Join-Path $caseRoot ($android+'SDK/platforms/android-36/android.jar'))}
        Write-File $caseRoot ($android+'SDK/build-tools/36.0.0/source.properties') 'Pkg.Revision=36.0.0'
        Write-File $caseRoot ($android+'SDK/cmdline-tools/16.0/source.properties') 'Pkg.Revision=16.0'
        Write-File $caseRoot ($android+'SDK/platform-tools/source.properties') 'Pkg.Revision=36.0.0'
        $ndk=if($case.Name -eq 'NdkVersion') {'26.0.0'}else{'27.2.12479018'}
        Write-File $caseRoot ($android+'NDK/source.properties') ('Pkg.Revision='+$ndk)
        $java=if($case.Name -eq 'JdkVersion') {'11.0.0'}else{'17.0.9+9'}
        Write-File $caseRoot ($android+'OpenJDK/release') ('JAVA_RUNTIME_VERSION="'+$java+'"')
        $abi=if($case.Name -eq 'AvdAbi') {'arm64-v8a'}else{'x86_64'}
        Write-File $caseRoot 'Avd/Medium_Phone.avd/config.ini' ("AvdId=Medium_Phone_API_37.0`nabi.type="+$abi+"`nimage.sysdir.1="+$profile.avd.image+"`n")
        $abis=if($case.Name -eq 'MissingArmAbi') {'x86_64'}else{'x86_64,arm64-v8a'}
        $bridge=if($case.Name -eq 'NoBridge') {'0'}else{'libndk_translation.so'}
        $exec=if($case.Name -eq 'NoBridgeExec') {'0'}else{'1'}
        Write-File $caseRoot 'StudioSdk/system-images/android-37.0/google_apis_playstore/x86_64/build.prop' ("ro.system.product.cpu.abilist="+$abis+"`nro.dalvik.vm.native.bridge="+$bridge+"`nro.enable.native.bridge.exec="+$exec+"`nro.build.version.sdk=37`n")
        $before=Digest $caseRoot
        $raw=@(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'Test-AndroidPreparation.ps1') -ProjectRoot $caseRoot -UnityEditorPath (Join-Path $caseRoot 'Editor') -AvdHome (Join-Path $caseRoot 'Avd') -AndroidStudioSdkPath (Join-Path $caseRoot 'StudioSdk'))
        $exitCode=$LASTEXITCODE
        $report=($raw -join "`n") | ConvertFrom-Json
        $preserved=$before -ceq (Digest $caseRoot)
        $passed=if($case.Code) {
            $exitCode -eq 1 -and !$report.StaticInputsReady -and $report.Errors.Count -eq 1 -and $report.Errors[0].Code -ceq $case.Code -and
                (!$case.Field -or $report.Errors[0].Field -ceq $case.Field)
        } else {$exitCode -eq 0 -and $report.StaticInputsReady -and $report.Errors.Count -eq 0 -and $report.Observed.ApplicationId -ceq 'com.morakmorak.prototype.game0003'}
        $passed=$passed -and $preserved -and $report.RuntimeCompatibility -ceq 'Unverified'
        $results.Add([pscustomobject]@{Name=$case.Name;Passed=$passed;ExitCode=$exitCode;InputsPreserved=$preserved;Errors=$report.Errors})
        if(!$passed) {$errors.Add('Failed fixture: '+$case.Name)}
    }
    foreach($path in $protected) {if((Get-FileHash -LiteralPath (Join-Path $ProjectRoot $path) -Algorithm SHA256).Hash -cne $hashes[$path]) {$errors.Add('Original changed: '+$path)}}
} catch {$errors.Add($_.Exception.Message)}
finally {
    $resolved=[IO.Path]::GetFullPath($temporaryRoot)
    $prefix=[IO.Path]::GetFullPath((Join-Path $ProjectRoot '.utmp')).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(!$resolved.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or ![IO.Path]::GetFileName($resolved).StartsWith('AndroidPreparation-',[StringComparison]::Ordinal)) {throw 'Unsafe fixture cleanup target'}
    if(Test-Path -LiteralPath $resolved) {Remove-Item -LiteralPath $resolved -Recurse -Force}
}
[pscustomobject]@{Cases=$results.Count;Passed=@($results | Where-Object Passed).Count;Results=@($results.ToArray());Errors=@($errors.ToArray());
    Scope='Isolated host text and placeholder-file fixtures with exit codes and input hashes. No Unity/compiler/SDK/adb/emulator/build/NUnit or Scene access.'} | ConvertTo-Json -Depth 7
if($errors.Count) {exit 1}
