function Resolve-KodiakBackupDirectory([string]$Root,[string]$PackageRoot,[string]$Directory='') {
    $candidate=$Root+'.Backups';if(-not [string]::IsNullOrWhiteSpace($Directory)){$candidate=$Directory}
    $resolved=Assert-KodiakUpgradeTree $candidate
    foreach($excluded in @($Root,$PackageRoot)){
        $parent=[IO.Path]::GetFullPath($excluded).TrimEnd('\')
        if($resolved -eq $parent -or $resolved.StartsWith($parent+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Choose a backup folder outside the installation and setup package.'}
    }
    return $resolved
}
function Read-KodiakUpgradeSettings([string]$InstallPath) {
    $root=Assert-KodiakUpgradeTree $InstallPath
    $recordPath=Join-Path $root 'installed.json';$settingsPath=Join-Path $root 'Api\appsettings.Production.json'
    if(-not (Test-Path -LiteralPath $recordPath) -or -not (Test-Path -LiteralPath $settingsPath)){throw 'Choose the existing Kodiak folder containing installed.json and Api.'}
    $record=Get-Content -LiteralPath $recordPath -Raw|ConvertFrom-Json
    if(-not $root.Equals([IO.Path]::GetFullPath($record.installPath).TrimEnd('\'),[StringComparison]::OrdinalIgnoreCase)){throw 'The installation manifest does not match this folder.'}
    $config=Get-Content -LiteralPath $settingsPath -Raw|ConvertFrom-Json
    if([string]::IsNullOrWhiteSpace($config.ConnectionStrings.TrackingDatabase)){throw 'The saved database connection is missing.'}
    return [pscustomobject]@{Root=$root;ConnectionString=$config.ConnectionStrings.TrackingDatabase;SiteName=$record.siteName}
}
# Upgrade helpers are kept separate so they can be tested without changing IIS.
function Assert-KodiakUpgradeTree([string]$Path) {
    $full=[IO.Path]::GetFullPath($Path).TrimEnd('\')
    if($full.StartsWith('\\') -or $full -eq [IO.Path]::GetPathRoot($full).TrimEnd('\')){throw 'Select a dedicated local installation folder.'}
    $ancestor=$full
    while($ancestor){
        if((Test-Path -LiteralPath $ancestor) -and ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Upgrade paths cannot contain symbolic links or junctions.'}
        $ancestor=Split-Path $ancestor -Parent
    }
    if(Test-Path -LiteralPath $full){
        foreach($item in Get-ChildItem -LiteralPath $full -Recurse -Force){
            if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Upgrade folders cannot contain symbolic links or junctions.'}
        }
    }
    return $full
}
function Merge-KodiakSettings($Defaults,$Existing) {
    $result=[ordered]@{}
    foreach($property in $Defaults.PSObject.Properties){$result[$property.Name]=$property.Value}
    foreach($property in $Existing.PSObject.Properties){
        if($result.Contains($property.Name) -and $result[$property.Name] -is [pscustomobject] -and $property.Value -is [pscustomobject]){
            $result[$property.Name]=Merge-KodiakSettings $result[$property.Name] $property.Value
        }else{$result[$property.Name]=$property.Value}
    }
    return [pscustomobject]$result
}
function Find-KodiakPgDump([string]$Path) {
    if($Path){
        $full=[IO.Path]::GetFullPath($Path)
        if((Split-Path $full -Leaf) -ne 'pg_dump.exe' -or -not (Test-Path -LiteralPath $full -PathType Leaf)){throw 'Choose a valid pg_dump.exe.'}
        return $full
    }
    $candidates=@()
    $command=Get-Command pg_dump.exe -ErrorAction SilentlyContinue
    if($command){$candidates+=$command.Source}
    foreach($registry in @('HKLM:\SOFTWARE\PostgreSQL\Installations','HKLM:\SOFTWARE\WOW6432Node\PostgreSQL\Installations')){
        if(Test-Path $registry){foreach($entry in Get-ChildItem $registry){$installation=Get-ItemProperty $entry.PSPath;if($installation.PSObject.Properties.Name -contains 'Base Directory'){$candidate=Join-Path $installation.'Base Directory' 'bin\pg_dump.exe';if(Test-Path -LiteralPath $candidate){$candidates+=$candidate}}}}
    }
    foreach($base in @($env:ProgramFiles,${env:ProgramFiles(x86)})){
        if($base -and (Test-Path (Join-Path $base 'PostgreSQL'))){
            $candidates+=@(Get-ChildItem (Join-Path $base 'PostgreSQL') -Directory | Sort-Object {try{[version]$_.Name}catch{[version]'0.0'}} -Descending | ForEach-Object {Join-Path $_.FullName 'bin\pg_dump.exe'} | Where-Object {Test-Path -LiteralPath $_})
        }
    }
    if(-not $candidates.Count){throw 'PostgreSQL backup tools were not found. Install matching PostgreSQL client tools and select pg_dump.exe on the Upgrade tab.'}
    return $candidates[0]
}
function Remove-KodiakUpgradeAppFolder([string]$Root,[string]$Name) {
    if($Name -notin @('Api','Web')){throw 'Only Api and Web can be replaced.'}
    $rootFull=Assert-KodiakUpgradeTree $Root
    $target=[IO.Path]::GetFullPath((Join-Path $rootFull $Name))
    if((Split-Path $target -Parent) -ne $rootFull){throw 'Replacement path escaped the installation.'}
    if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target -Recurse -Force}
}
function Upgrade-Kodiak([string]$PackageRoot,[string]$InstallPath,[string]$PgDumpPath='',[string]$BackupDirectory='',[string]$ConnectionString='') {
    Assert-Administrator
    $root=Assert-KodiakUpgradeTree $InstallPath
    $recordPath=Join-Path $root 'installed.json';$configPath=Join-Path $root 'Api\appsettings.Production.json'
    if(-not (Test-Path -LiteralPath $recordPath) -or -not (Test-Path -LiteralPath $configPath)){throw 'Select the existing Kodiak installation folder containing installed.json and Api.'}
    if(Test-Path (Join-Path $root 'upgrade-state.json')){throw 'An earlier upgrade requires recovery. Restore its database and application backup before attempting another upgrade.'}
    $record=Get-Content -LiteralPath $recordPath -Raw | ConvertFrom-Json
    if(-not $root.Equals([IO.Path]::GetFullPath($record.installPath).TrimEnd('\'),[StringComparison]::OrdinalIgnoreCase) -or $record.siteName -notmatch '^[A-Za-z][A-Za-z0-9_-]{0,49}$'){throw 'The installation manifest does not match this folder.'}
    if(Test-Path (Join-Path $root 'Api\app_offline.htm')){throw 'This installation is already in maintenance mode. Complete its maintenance/recovery before upgrading.'}
    $package=Assert-KodiakUpgradeTree $PackageRoot
    if($package.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -or $package -eq $root){throw 'The upgrade package must be outside the installation.'}
    foreach($required in @('Api\Kodiak.ContainerTracking.Api.exe','Api\appsettings.json','Web\index.html','manifest.json')){
        if(-not (Test-Path -LiteralPath (Join-Path $package $required) -PathType Leaf)){throw 'The upgrade package is incomplete.'}
    }
    $manifest=Get-Content (Join-Path $package 'manifest.json') -Raw | ConvertFrom-Json
    if($record.PSObject.Properties.Name -contains 'version'){
        if([version]$record.version -gt [version]$manifest.version){throw 'The installed version is newer than this setup package. Downgrades are blocked.'}
    }
    foreach($entry in $manifest.files){
        $file=[IO.Path]::GetFullPath((Join-Path $package $entry.path))
        if(-not $file.StartsWith($package+'\',[StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.sha256){throw 'The upgrade package failed its integrity check.'}
    }
    $config=Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $originalConnection=$config.ConnectionStrings.TrackingDatabase
    $connection=$originalConnection;if(-not [string]::IsNullOrWhiteSpace($ConnectionString)){$connection=$ConnectionString}
    if(-not $originalConnection -or -not $connection){throw 'The installed database connection is missing.'}
    foreach($section in @('PhotoStorage','ContainerStorage','EmailProtection')){
        if($config.PSObject.Properties.Name -contains $section){
            foreach($property in $config.$section.PSObject.Properties | Where-Object {$_.Name -in @('RootPath','KeyPath')}){
                $storagePath=[string]$property.Value
                if(-not [IO.Path]::IsPathRooted($storagePath)){$storagePath=Join-Path (Join-Path $root 'Api') $storagePath}
                $storagePath=[IO.Path]::GetFullPath($storagePath).TrimEnd('\')
                foreach($name in @('Api','Web')){if($storagePath -eq (Join-Path $root $name) -or $storagePath.StartsWith((Join-Path $root $name)+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Uploaded data or keys are inside Api/Web. Move them to Data and update configuration before upgrading.'}}
            }
        }
    }
    $dump=Find-KodiakPgDump $PgDumpPath
    if(-not (Test-Path -LiteralPath (Join-Path (Split-Path $dump) 'pg_restore.exe'))){throw 'pg_restore.exe is required beside pg_dump.exe.'}
    Import-Module WebAdministration
    $site=Get-Website -Name $record.siteName
    if(-not $site -or -not ([IO.Path]::GetFullPath($site.physicalPath)).TrimEnd('\').Equals((Join-Path $root 'Api'),[StringComparison]::OrdinalIgnoreCase)){throw 'The installed IIS website does not match the selected folder.'}
    $poolName=[string]$site.applicationPool
    if(-not $poolName){throw 'The installed application pool was not found.'}
    $poolSites=@(Get-Website | Where-Object {$_.applicationPool -eq $poolName})
    if($poolSites.Count -ne 1){throw 'Upgrade requires a dedicated IIS application pool.'}
    $exe=Join-Path $package 'Api\Kodiak.ContainerTracking.Api.exe'
    [void](Invoke-SetupTask $exe @{Action='upgrade-check';ConnectionString=$connection})
    $backupRoot=Resolve-KodiakBackupDirectory $root $package $BackupDirectory
    if(-not (Test-Path -LiteralPath $backupRoot)){[IO.Directory]::CreateDirectory($backupRoot)|Out-Null}
    $job=Join-Path $backupRoot ((Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8));Set-PrivateDirectory $job
    $script:LogFile=Join-Path $job 'upgrade.log'
    $siteWasRunning=([string]$site.state -eq 'Started');$poolWasRunning=((Get-WebAppPoolState -Name $poolName).Value -eq 'Started')
    $changed=$false;$quiesced=$false
    try {
        Write-SetupLog 'Stopping the Kodiak website and its dedicated application pool for a consistent backup...'
        if($siteWasRunning){Stop-Website -Name $record.siteName};if($poolWasRunning){Stop-WebAppPool -Name $poolName}
        $deadline=(Get-Date).AddSeconds(60)
        while((Get-WebAppPoolState -Name $poolName).Value -ne 'Stopped'){
            if((Get-Date) -gt $deadline){throw 'The application pool did not stop. Application files were not replaced.'};Start-Sleep -Milliseconds 250
        }
        # app_offline also prevents accidental IIS startup during migration or recovery.
        Set-Content -LiteralPath (Join-Path $root 'Api\app_offline.htm') -Value 'Kodiak upgrade is in progress.'
        $quiesced=$true
        $snapshot=Join-Path $job 'snapshot';[IO.Directory]::CreateDirectory($snapshot)|Out-Null
        Write-SetupLog 'Backing up the PostgreSQL database and verifying the archive...'
        [void](Invoke-SetupTask $exe @{Action='backup';ConnectionString=$originalConnection;BackupPath=(Join-Path $snapshot 'database.dump');PgDumpPath=$dump})
        if($connection -cne $originalConnection){
            Write-SetupLog 'Backing up the selected target database before applying migrations...'
            [void](Invoke-SetupTask $exe @{Action='backup';ConnectionString=$connection;BackupPath=(Join-Path $snapshot 'target-database.dump');PgDumpPath=$dump})
        }
        Write-SetupLog 'Backing up application files, settings, images, documents and encryption keys...'
        $files=Join-Path $snapshot 'Files';[IO.Directory]::CreateDirectory($files)|Out-Null
        foreach($item in Get-ChildItem -LiteralPath $root -Force){Copy-Item -LiteralPath $item.FullName -Destination $files -Recurse -Force}
        Remove-Item -LiteralPath (Join-Path $files 'Api\app_offline.htm') -Force
        $hashes=@(Get-ChildItem -LiteralPath $snapshot -Recurse -File | ForEach-Object {@{path=$_.FullName.Substring($snapshot.Length+1).Replace('\','/');sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}})
        @{targetVersion=$manifest.version;createdUtc=[DateTime]::UtcNow.ToString('o');files=$hashes} | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $snapshot 'backup-manifest.json') -Encoding UTF8
        Add-Type -AssemblyName System.IO.Compression;Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip=Join-Path $job 'Kodiak-backup.zip'
        $writer=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
        try{
            foreach($file in Get-ChildItem -LiteralPath $snapshot -Recurse -File){
                $entryName=$file.FullName.Substring($snapshot.Length+1).Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($writer,$file.FullName,$entryName,[IO.Compression.CompressionLevel]::Optimal)
            }
        }finally{$writer.Dispose()}
        $archive=[IO.Compression.ZipFile]::OpenRead($zip)
        try{
            foreach($entry in $hashes){
                $stored=$archive.GetEntry($entry.path);if(-not $stored){throw 'Backup ZIP verification failed.'}
                $stream=$stored.Open();$sha=[Security.Cryptography.SHA256]::Create()
                try{$hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','');if($hash -ne $entry.sha256){throw 'Backup ZIP verification failed.'}}finally{$sha.Dispose();$stream.Dispose()}
            }
        }finally{$archive.Dispose()}
        Write-SetupLog ('Verified backup ZIP: '+$zip)
        $stage=Join-Path $job 'new';[IO.Directory]::CreateDirectory($stage)|Out-Null
        foreach($name in @('Api','Web')){Copy-Item -LiteralPath (Join-Path $package $name) -Destination $stage -Recurse -Force}
        # Retain installation-specific values, adding newly introduced default settings.
        foreach($old in Get-ChildItem -LiteralPath (Join-Path $root 'Api') -Filter 'appsettings*.json' -File){
            $destination=Join-Path $stage ('Api\'+$old.Name)
            if(Test-Path -LiteralPath $destination){
                $merged=Merge-KodiakSettings (Get-Content -LiteralPath $destination -Raw|ConvertFrom-Json) (Get-Content -LiteralPath $old.FullName -Raw|ConvertFrom-Json)
                $merged|ConvertTo-Json -Depth 64|Set-Content -LiteralPath $destination -Encoding UTF8
            }else{Copy-Item -LiteralPath $old.FullName -Destination $destination}
        }
        $productionPath=Join-Path $stage 'Api\appsettings.Production.json'
        $production=Get-Content -LiteralPath $productionPath -Raw|ConvertFrom-Json
        $production.ConnectionStrings.TrackingDatabase=$connection
        $production|ConvertTo-Json -Depth 64|Set-Content -LiteralPath $productionPath -Encoding UTF8
        if(Test-Path (Join-Path $root 'Api\web.config')){Copy-Item -LiteralPath (Join-Path $root 'Api\web.config') -Destination (Join-Path $stage 'Api\web.config') -Force}
        @{backup=$zip;phase='Replacing application files';targetVersion=$manifest.version}|ConvertTo-Json|Set-Content (Join-Path $root 'upgrade-state.json')
        $changed=$true
        Write-SetupLog 'Replacing API and Vue files. The Data folder and external storage are retained...'
        foreach($name in @('Api','Web')){
            Remove-KodiakUpgradeAppFolder $root $name
            Copy-Item -LiteralPath (Join-Path $stage $name) -Destination $root -Recurse -Force
            if($name -eq 'Api'){Set-Content -LiteralPath (Join-Path $root 'Api\app_offline.htm') -Value 'Kodiak upgrade is in progress.'}
        }
        Write-SetupLog 'Applying included database migrations without resetting accounts or seeding demo data...'
        [void](Invoke-SetupTask (Join-Path $root 'Api\Kodiak.ContainerTracking.Api.exe') @{Action='upgrade';ConnectionString=$connection;SeedGeography=$false})
        Remove-Item -LiteralPath (Join-Path $root 'Api\app_offline.htm') -Force
        Start-WebAppPool -Name $poolName;Start-Website -Name $record.siteName
        # Probe the existing binding, preserving its domain, IP, port and certificate.
        $binding=@($site.bindings.Collection | Where-Object {$_.protocol -in @('http','https')}) | Select-Object -First 1
        if(-not $binding){throw 'No HTTP/HTTPS binding was found for the health check.'}
        $parts=$binding.bindingInformation -split ':'
        $options=@{AccessMode='office';SiteName=$record.siteName;WebPort=[int]$parts[1];BindingIP=$parts[0];HostName=$parts[2];Https=($binding.protocol -eq 'https');CertificateThumbprint='';PublicIP='';OpenFirewall=$false}
        if($binding.protocol -eq 'https'){$options.CertificateThumbprint=[string]$binding.certificateHash;if($binding.certificateHash -is [byte[]]){$options.CertificateThumbprint=[BitConverter]::ToString($binding.certificateHash).Replace('-','')}}
        $connect='127.0.0.1';if($parts[0] -ne '*'){$connect=$parts[0]}
        $hostName=$parts[2];if(-not $hostName){$hostName=$connect}
        Test-KodiakSite $options $binding.protocol ([pscustomobject]@{HostName=$hostName;ConnectAddress=$connect})
        $record|Add-Member -NotePropertyName version -NotePropertyValue $manifest.version -Force
        $record|Add-Member -NotePropertyName upgradedUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
        $record|ConvertTo-Json -Depth 12|Set-Content -LiteralPath $recordPath -Encoding UTF8
        Remove-Item -LiteralPath (Join-Path $root 'upgrade-state.json') -Force
        if(-not $siteWasRunning){Stop-Website -Name $record.siteName};if(-not $poolWasRunning){Stop-WebAppPool -Name $poolName}
        Write-SetupLog 'Upgrade completed. Existing database records, settings and uploaded files were retained.'
        return [pscustomobject]@{Url=$record.url;Backup=$zip}
    } catch {
        if($changed){
            Stop-Website -Name $record.siteName -ErrorAction SilentlyContinue;Stop-WebAppPool -Name $poolName -ErrorAction SilentlyContinue
            if(Test-Path (Join-Path $root 'Api')){Set-Content -LiteralPath (Join-Path $root 'Api\app_offline.htm') -Value 'Kodiak upgrade needs recovery. Contact the administrator.'}
            Write-SetupLog ('Upgrade stopped. The site remains offline. Restore BOTH database.dump and Files from the verified backup before reopening. Backup folder: '+$job)
        }else{
            if($quiesced){Remove-Item -LiteralPath (Join-Path $root 'Api\app_offline.htm') -Force -ErrorAction SilentlyContinue}
            if($poolWasRunning){Start-WebAppPool -Name $poolName};if($siteWasRunning){Start-Website -Name $record.siteName}
        }
        throw
    }
}

