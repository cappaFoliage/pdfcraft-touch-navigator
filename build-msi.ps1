$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$dist = Join-Path $PSScriptRoot 'dist'
$app = Join-Path $dist 'PdfCraftTouchNavigator.exe'
if (!(Test-Path -LiteralPath $app)) { throw 'Build Navigator.exe first.' }
$stage = Join-Path $dist ('msi-build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$cab = Join-Path $stage 'payload.cab'
$msi = Join-Path $dist 'PDFCraft-TouchNavigator-1.1.0.msi'
if (Test-Path -LiteralPath $msi) { Remove-Item -LiteralPath $msi -Force }
$files = @(
    @{id='NavigatorExe'; path=$app; name='PDFCRA~1.EXE|PdfCraftTouchNavigator.exe'; version='1.1.0.0'},
    @{id='Readme'; path=(Join-Path $PSScriptRoot 'README.md'); name='README.md'; version=''},
    @{id='License'; path=(Join-Path $PSScriptRoot 'LICENSE'); name='LICENSE'; version=''}
)
$ddf = Join-Path $stage 'payload.ddf'
$lines = @('.OPTION EXPLICIT','.Set Cabinet=on','.Set Compress=on','.Set CompressionType=MSZIP','.Set CabinetNameTemplate=payload.cab',('.Set DiskDirectoryTemplate="'+$stage+'"'),('.Set InfFileName="'+(Join-Path $stage 'payload.inf')+'"'),('.Set RptFileName="'+(Join-Path $stage 'payload.rpt')+'"'))
foreach($f in $files){$lines += ('"'+$f.path+'" '+$f.id)}
[IO.File]::WriteAllLines($ddf,$lines,[Text.Encoding]::Default)
& "$env:WINDIR\System32\makecab.exe" /F $ddf | Out-Null
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $cab)) { throw 'Cabinet build failed.' }

# Real Windows Installer database: only standard tables/actions, no custom action code.
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($msi,3)
function Import-Table([string]$name,[string[]]$cols,[string[]]$types,[string[]]$keys,[object[]]$rows) {
    $idt=Join-Path $stage ($name+'.idt')
    $head=@(($cols -join "`t"),($types -join "`t"),((@($name)+$keys) -join "`t"))
    $body=foreach($row in $rows){($row -join "`t")}
    [IO.File]::WriteAllLines($idt,(@($head)+@($body)),[Text.Encoding]::ASCII)
    $db.Import($stage,($name+'.idt'))
}
$product='{E8C06752-2431-470A-BA3A-1942BF54C4C2}'
$upgrade='{B130C7C4-0B28-4B98-94F3-F3D3B4F779AA}'
$component='{2AAFCC7E-AC31-4A70-AF77-F0C0D4C0B5CA}'
Import-Table 'Property' @('Property','Value') @('s72','l0') @('Property') @(
    ,@('ProductName','PDFCraft Touch Navigator')
    ,@('ProductCode',$product)
    ,@('ProductVersion','1.1.0')
    ,@('ProductLanguage','1033')
    ,@('Manufacturer','Touch Navigator contributors')
    ,@('UpgradeCode',$upgrade)
    ,@('ARPNOMODIFY','1')
    ,@('ARPNOREPAIR','1')
    ,@('REBOOT','ReallySuppress')
)
Import-Table 'Directory' @('Directory','Directory_Parent','DefaultDir') @('s72','S72','l255') @('Directory') @(
    ,@('TARGETDIR','','SourceDir')
    ,@('LocalAppDataFolder','TARGETDIR','.')
    ,@('INSTALLDIR','LocalAppDataFolder','PDFCRA~1|PDFCraft Touch Navigator')
    ,@('ProgramMenuFolder','TARGETDIR','.')
)
Import-Table 'Component' @('Component','ComponentId','Directory_','Attributes','Condition','KeyPath') @('s72','S38','s72','i2','S255','S72') @('Component') @(
    ,@('CmpApp',$component,'INSTALLDIR','260','','RegInstalled')
)
Import-Table 'Feature' @('Feature','Feature_Parent','Title','Description','Display','Level','Directory_','Attributes') @('s38','S38','L64','L255','I2','i2','S72','i2') @('Feature') @(
    ,@('Main','','PDFCraft Touch Navigator','PDF folder navigation','1','1','INSTALLDIR','0')
)
Import-Table 'FeatureComponents' @('Feature_','Component_') @('s38','s72') @('Feature_','Component_') @(,@('Main','CmpApp'))
$fileRows=@(); $n=0
foreach($f in $files){$n++;$fileRows+=,@($f.id,'CmpApp',$f.name,(Get-Item -LiteralPath $f.path).Length,$f.version,'','16384',$n)}
Import-Table 'File' @('File','Component_','FileName','FileSize','Version','Language','Attributes','Sequence') @('s72','s72','l255','i4','S72','S20','I2','i2') @('File') $fileRows
Import-Table 'Media' @('DiskId','LastSequence','DiskPrompt','Cabinet','VolumeLabel','Source') @('i2','i4','L64','S255','S32','S72') @('DiskId') @(,@('1','3','','#payload.cab','',''))
Import-Table 'Registry' @('Registry','Root','Key','Name','Value','Component_') @('s72','i2','l255','L255','L0','s72') @('Registry') @(
    ,@('RegInstalled','1','Software\PDFCraftTouchNavigator','Installed','#1','CmpApp')
    ,@('RegMenu','1','Software\Classes\SystemFileAssociations\.pdf\shell\PdfCraftTouchNavigator','','Open in PDFCraft Touch Navigator','CmpApp')
    ,@('RegIcon','1','Software\Classes\SystemFileAssociations\.pdf\shell\PdfCraftTouchNavigator','Icon','[#NavigatorExe]','CmpApp')
    ,@('RegCommand','1','Software\Classes\SystemFileAssociations\.pdf\shell\PdfCraftTouchNavigator\command','','"[#NavigatorExe]" "%1"','CmpApp')
)
Import-Table 'Shortcut' @('Shortcut','Directory_','Name','Component_','Target','Arguments','Description','Hotkey','Icon_','IconIndex','ShowCmd','WkDir') @('s72','s72','l128','s72','s72','S255','L255','I2','S72','I2','I2','S72') @('Shortcut') @(
    ,@('StartShortcut','ProgramMenuFolder','PDFCRA~1|PDFCraft Touch Navigator','CmpApp','[#NavigatorExe]','','Open PDFCraft with folder navigation','','','','1','INSTALLDIR')
)
$execRows=@(
    ,@('CostInitialize','','800'); ,@('FileCost','','900'); ,@('CostFinalize','','1000'); ,@('InstallValidate','','1400'); ,@('InstallInitialize','','1500'); ,@('ProcessComponents','','1600'); ,@('UnpublishFeatures','','1800'); ,@('RemoveRegistryValues','','2600'); ,@('RemoveShortcuts','','3200'); ,@('RemoveFiles','','3500'); ,@('RemoveFolders','','3600'); ,@('InstallFiles','','4000'); ,@('CreateShortcuts','','4500'); ,@('WriteRegistryValues','','5000'); ,@('RegisterUser','','6000'); ,@('RegisterProduct','','6100'); ,@('PublishFeatures','','6300'); ,@('PublishProduct','','6400'); ,@('InstallFinalize','','6600')
)
Import-Table 'InstallExecuteSequence' @('Action','Condition','Sequence') @('s72','S255','I2') @('Action') $execRows
Import-Table 'InstallUISequence' @('Action','Condition','Sequence') @('s72','S255','I2') @('Action') @(
    ,@('CostInitialize','','800'); ,@('FileCost','','900'); ,@('CostFinalize','','1000'); ,@('ExecuteAction','','1300')
)
Import-Table 'AdminExecuteSequence' @('Action','Condition','Sequence') @('s72','S255','I2') @('Action') @(
    ,@('CostInitialize','','800'); ,@('FileCost','','900'); ,@('CostFinalize','','1000'); ,@('InstallValidate','','1400'); ,@('InstallInitialize','','1500'); ,@('InstallAdminPackage','','3900'); ,@('InstallFiles','','4000'); ,@('InstallFinalize','','6600')
)
$record=$installer.CreateRecord(2)
$record.GetType().InvokeMember('StringData','SetProperty',$null,$record,@(1,'payload.cab')) | Out-Null
$record.SetStream(2,$cab)
$view=$db.OpenView('INSERT INTO `_Streams` (`Name`,`Data`) VALUES (?,?)')
$view.Execute($record); $view.Close()
$summary=$db.SummaryInformation(20)
function Set-Summary([int]$index,$value){$summary.GetType().InvokeMember('Property','SetProperty',$null,$summary,@($index,$value))|Out-Null}
Set-Summary 1 1252
Set-Summary 2 'Installation Database'
Set-Summary 3 'PDFCraft Touch Navigator 1.1.0'
Set-Summary 4 'Touch Navigator contributors'
Set-Summary 7 'x64;1033'
Set-Summary 9 ('{'+[Guid]::NewGuid().ToString().ToUpperInvariant()+'}')
Set-Summary 14 500
Set-Summary 15 10
Set-Summary 18 'Windows Installer'
Set-Summary 19 2
$summary.Persist(); $db.Commit()
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($summary)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
Write-Host "Built: $msi"
