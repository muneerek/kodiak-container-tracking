$ErrorActionPreference='Stop'
. (Join-Path (Split-Path $PSScriptRoot) 'scripts\Setup-Core.ps1')
Add-Type -AssemblyName System.Windows.Forms
function Check($Condition,[string]$Message){if(-not $Condition){throw $Message}}
function Assert-Administrator {}
function Set-PrivateDirectory([string]$Path){[IO.Directory]::CreateDirectory($Path)|Out-Null}
function Import-Module {}
function Get-Website {param([string]$Name) return $script:site}
function Get-WebAppPoolState {param($Name) return @{Value=$script:poolState}}
function Stop-Website {param($Name) $script:site.state='Stopped'}
function Start-Website {param($Name) $script:site.state='Started'}
function Stop-WebAppPool {param($Name) $script:poolState='Stopped'}
function Start-WebAppPool {param($Name) $script:poolState='Started'}
function Test-KodiakSite {param($Options,$Scheme,$ProbePlan) if($script:failure -eq 'health'){throw 'test health failure'}}
function Invoke-SetupTask {param($Executable,$Request)
    $script:actions+=@($Request.Action);$script:requests+=@($Request)
    if($Request.Action -eq $script:failure){throw 'injected failure'}
    if($Request.Action -eq 'backup'){Set-Content -LiteralPath $Request.BackupPath -Value 'test database archive'}
    return @{ok=$true}
}
$testRoot=Join-Path $env:TEMP ('kodiak-upgrade-test-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $testRoot|Out-Null
try {
    $bin=Join-Path $testRoot 'bin';New-Item -ItemType Directory $bin|Out-Null
    foreach($name in @('pg_dump.exe','pg_restore.exe')){Set-Content (Join-Path $bin $name) 'test'}
    foreach($scenario in @('success','selected','backup','upgrade','health')){
        $script:failure=$scenario;$script:actions=@();$script:requests=@();$script:poolState='Started'
        $root=Join-Path $testRoot $scenario;$pkg=Join-Path $testRoot ($scenario+'-package')
        foreach($dir in @('Api','Web','Data\Photos','Data\ContainerAttachments','Data\EmailKeys')){New-Item -ItemType Directory (Join-Path $root $dir) -Force|Out-Null}
        foreach($dir in @('Api','Web')){New-Item -ItemType Directory (Join-Path $pkg $dir) -Force|Out-Null}
        Set-Content (Join-Path $root 'Api\obsolete.dll') 'old API'
        Set-Content (Join-Path $root 'Api\web.config') '<configuration>custom</configuration>'
        Set-Content (Join-Path $root 'Web\old.js') 'old Vue'
        foreach($dir in @('Photos','ContainerAttachments','EmailKeys')){Set-Content (Join-Path $root ('Data\'+$dir+'\keep')) ('retained-'+$dir)}
        @{ConnectionStrings=@{TrackingDatabase='test-connection'};Jwt=@{SigningKey='retained-secret'};PhotoStorage=@{RootPath=(Join-Path $root 'Data\Photos')};ContainerStorage=@{RootPath=(Join-Path $root 'Data\ContainerAttachments')}}|ConvertTo-Json -Depth 6|Set-Content (Join-Path $root 'Api\appsettings.Production.json')
        '{"Feature":{"Existing":true},"Timeout":42}'|Set-Content (Join-Path $root 'Api\appsettings.json')
        @{installPath=$root;siteName='KodiakTest';url='http://localhost:8080/'}|ConvertTo-Json|Set-Content (Join-Path $root 'installed.json')
        'new API'|Set-Content (Join-Path $pkg 'Api\Kodiak.ContainerTracking.Api.exe')
        '{"Feature":{"New":true,"Existing":false},"Timeout":15}'|Set-Content (Join-Path $pkg 'Api\appsettings.json')
        '<configuration>new</configuration>'|Set-Content (Join-Path $pkg 'Api\web.config')
        'new Vue'|Set-Content (Join-Path $pkg 'Web\index.html')
        $files=@(Get-ChildItem $pkg -Recurse -File|ForEach-Object {@{path=$_.FullName.Substring($pkg.Length+1).Replace('\','/');sha256=(Get-FileHash $_.FullName).Hash}})
        @{version='0.3.0';files=$files}|ConvertTo-Json -Depth 6|Set-Content (Join-Path $pkg 'manifest.json')
        $script:site=[pscustomobject]@{name='KodiakTest';physicalPath=(Join-Path $root 'Api');applicationPool='KodiakTest';state='Started';bindings=@{Collection=@([pscustomobject]@{protocol='http';bindingInformation='*:8080:'})}}
        $failed=$false
        $loaded=Read-KodiakUpgradeSettings $root
        Check ($loaded.ConnectionString -eq 'test-connection' -and $loaded.Root -eq $root) 'Saved connection was not loaded'
        $backupDirectory='';$target=''
        if($scenario -eq 'selected'){$backupDirectory=Join-Path $testRoot 'chosen-backups';$target='selected-connection'}
        $rejected=$false;try{Resolve-KodiakBackupDirectory $root $pkg (Join-Path $root 'Data\backup')|Out-Null}catch{$rejected=$true};Check $rejected 'Backup directory inside installation was accepted'
        try{$result=Upgrade-Kodiak $pkg $root (Join-Path $bin 'pg_dump.exe') $backupDirectory $target}catch{$failed=$true;if($scenario -in @('success','selected')){throw}}
        Check ($failed -eq ($scenario -notin @('success','selected'))) ('Unexpected outcome: '+$scenario)
        foreach($dir in @('Photos','ContainerAttachments','EmailKeys')){Check ((Get-Content (Join-Path $root ('Data\'+$dir+'\keep')) -Raw).Trim() -eq ('retained-'+$dir)) 'Data changed'}
        if($scenario -eq 'backup'){
            Check (Test-Path (Join-Path $root 'Api\obsolete.dll')) 'Backup failure replaced files'
            Check ($script:site.state -eq 'Started') 'Backup failure did not restart website'
            Check (-not (Test-Path (Join-Path $root 'Api\app_offline.htm'))) 'Backup failure left maintenance file'
        }else{
            Check (-not (Test-Path (Join-Path $root 'Api\obsolete.dll'))) 'Stale API file retained'
            Check (-not (Test-Path (Join-Path $root 'Web\old.js'))) 'Stale Vue file retained'
            $settings=Get-Content (Join-Path $root 'Api\appsettings.json') -Raw|ConvertFrom-Json
            Check ($settings.Feature.New -and $settings.Feature.Existing -and $settings.Timeout -eq 42) 'Settings merge failed'
            $production=Get-Content (Join-Path $root 'Api\appsettings.Production.json') -Raw|ConvertFrom-Json
            Check ($production.Jwt.SigningKey -eq 'retained-secret') 'JWT secret changed'
            $expectedBackup=$root+'.Backups';if($scenario -eq 'selected'){$expectedBackup=$backupDirectory}
            $zip=@(Get-ChildItem $expectedBackup -Recurse -Filter '*.zip')[0]
            if($scenario -eq 'selected'){
                Check ($production.ConnectionStrings.TrackingDatabase -eq 'selected-connection') 'Selected connection was not saved'
                $backups=@($script:requests|Where-Object {$_.Action -eq 'backup'})
                Check ($backups.Count -eq 2) 'Both original and selected databases must be backed up'
                Check ($backups[0].ConnectionString -eq 'test-connection') 'Original database backup used wrong connection'
                Check ($backups[1].ConnectionString -eq 'selected-connection') 'Target database backup used wrong connection'
                $migration=@($script:requests|Where-Object {$_.Action -eq 'upgrade'})[0]
                Check ($migration.ConnectionString -eq 'selected-connection') 'Migration used wrong database'
            }else{Check ($production.ConnectionStrings.TrackingDatabase -eq 'test-connection') 'Saved connection was not preserved'}
            $archive=[IO.Compression.ZipFile]::OpenRead($zip.FullName)
            try{if($scenario -eq 'selected'){Check ($null -ne $archive.GetEntry('target-database.dump')) 'Missing selected database backup'};foreach($entry in @('database.dump','Files/Api/obsolete.dll','Files/Data/Photos/keep','Files/Data/EmailKeys/keep')){Check ($null -ne $archive.GetEntry($entry)) ('Missing backup entry '+$entry)}}finally{$archive.Dispose()}
            if($scenario -in @('success','selected')){
                Check ($script:site.state -eq 'Started') 'Successful upgrade remained offline'
                Check (-not (Test-Path (Join-Path $root 'upgrade-state.json'))) 'Successful upgrade retained failure marker'
            }else{
                Check ($script:site.state -eq 'Stopped') 'Failed upgrade reopened mismatched application'
                Check (Test-Path (Join-Path $root 'Api\app_offline.htm')) 'Failed upgrade missing maintenance file'
                Check (Test-Path (Join-Path $root 'upgrade-state.json')) 'Failed upgrade missing recovery marker'
            }
        }
    }
    $script:LogFile=$null
    Write-Host 'Passed: upgrade ZIP contents, settings merge, stale file replacement, Data preservation, backup abort, migration failure and health failure recovery. IIS and real databases were not changed.'
}finally{
    $script:LogFile=$null
    $resolved=[IO.Path]::GetFullPath($testRoot)
    if(-not $resolved.StartsWith([IO.Path]::GetFullPath($env:TEMP).TrimEnd('\')+'\kodiak-upgrade-test-',[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe test cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
