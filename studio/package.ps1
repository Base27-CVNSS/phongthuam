# Run from the repository root on the Windows x64 build host.
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
$dir = "$PWD\bundle\studio"
$runtime = "$dir\runtime"
New-Item -ItemType Directory -Force $dir | Out-Null
dotnet build studio/Studio.csproj -p:UseInboxFramework=true -c Release -o "$dir" -p:DebugType=None -p:DebugSymbols=false
Copy-Item studio/mixer.dll,studio/worker.py,studio/LICENSE,studio/requirements.txt $dir
Copy-Item LICENSE,NOTICE,THIRD-PARTY-NOTICES.md,DIEU-KHOAN.md bundle
Copy-Item src bundle -Recurse
Copy-Item studio/Terms.txt bundle/Terms.txt
if (!(Test-Path "$dir\Terms.txt")) { throw 'Terms missing' }
# Only materialize the selected HF snapshots. No external links or login state.
python -c "import shutil; shutil.copytree('studio/models/hub','bundle/studio/models/hub',ignore=shutil.ignore_patterns('blobs','.locks','.no_exist'))"
Invoke-WebRequest 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' -OutFile embed.zip
Expand-Archive embed.zip -DestinationPath $runtime
foreach ($name in 'python.exe','python312.dll') {
  $sig = Get-AuthenticodeSignature "$runtime\$name"
  if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Python Software Foundation') { throw "Unexpected Python signature: $name $($sig.Status)" }
}
Set-Content "$runtime\python312._pth" -Value @('python312.zip','.','Lib\site-packages','import site') -Encoding ascii
python -m pip install --disable-pip-version-check --no-compile --only-binary=:all: --target "$runtime\Lib\site-packages" -r studio/requirements.txt
Remove-Item "$runtime\Lib\site-packages\bin" -Recurse -Force -ErrorAction SilentlyContinue
$crt = Get-ChildItem 'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Redist\MSVC\*\x64\Microsoft.VC143.CRT' -Directory | Sort-Object FullName -Descending | Select-Object -First 1
if (!$crt) { throw 'Missing VC runtime' }
Copy-Item "$($crt.FullName)\*.dll" $runtime -Force
$compiler = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'
if (!(Test-Path $compiler)) { choco install innosetup -y --no-progress }
& $compiler /Qp studio\offline.iss
$installer = Get-Item site\PhongThuAm-Setup-x64.exe
$dest = "$env:RUNNER_TEMP\Thu am Viet"
$install = Start-Process $installer.FullName -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=""$dest""" -Wait -PassThru
if ($install.ExitCode -ne 0) { throw "Setup failed: $($install.ExitCode)" }
$installed = "$dest\studio"
Copy-Item studio\test.py $installed
if (!(Test-Path (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Phòng thu âm Việt.lnk'))) { throw 'Desktop shortcut missing' }
if (!(Test-Path (Join-Path ([Environment]::GetFolderPath('Programs')) 'Phòng thu âm Việt.lnk'))) { throw 'Start shortcut missing' }
Write-Host 'Start + Desktop shortcuts OK'
$oldPath = $env:PATH
try {
  $env:PATH = "$env:WINDIR\System32;$env:WINDIR"
  $env:DOTNET_ROOT = "$dest\no-system-runtime"
  $env:HF_HUB_OFFLINE = '1'
  $env:PYTHONDONTWRITEBYTECODE = '1'
  Push-Location $installed
  & .\runtime\python.exe -I -B -X utf8 test.py --real --extended
  $smoke = Start-Process .\PhongThuAm.exe -ArgumentList '--check-voices' -PassThru
  if (!$smoke.WaitForExit(150000) -or $smoke.ExitCode -ne 0) { Get-Content "$env:TEMP\studio-check.txt" -ErrorAction SilentlyContinue; throw 'WinForms voice list check failed' }
  New-Item -Type Directory -Force "$env:GITHUB_WORKSPACE\ui-review" | Out-Null
  Copy-Item "$env:TEMP\studio-screen.png","$env:TEMP\consent-screen.png" "$env:GITHUB_WORKSPACE\ui-review"
  Write-Host 'Installed WinForms + bundled engine OK'
} finally {
  Pop-Location
  $env:PATH = $oldPath
}
$hash = (Get-FileHash $installer.FullName).Hash.ToLower()
$size = [Math]::Ceiling($installer.Length / 1MB)
$disk = [Math]::Round((Get-ChildItem bundle -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1MB, 2)
"SHA-256 $hash | Installer $size MiB | Installed payload $disk MiB" | Tee-Object -FilePath $env:GITHUB_STEP_SUMMARY -Append
"$hash  $($installer.Name)" | Set-Content site/SHA256.txt -Encoding ascii
$html = (Get-Content site/index.html -Raw).Replace('INSTALLER_HASH',$hash).Replace('INSTALLER_SIZE',"$size").Replace('PAYLOAD_SIZE',"$disk").Replace('BUILD_RUN',$env:GITHUB_RUN_ID)
Set-Content site/index.html -Value $html -Encoding utf8NoBOM
tar -cf payload.tar -C bundle .
