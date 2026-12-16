[Setup]
AppId=LongNgo.PhongThuAmViet.CPU
AppName=Phòng thu âm Việt
AppVersion=0.2.1
MinVersion=10.0.18362
SetupIconFile=studio.ico
AppPublisher=Long Ngo
AppPublisherURL=https://base27-cvnss.github.io/phongthuam/
DefaultDirName={localappdata}\Programs\PhongThuAmViet
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\site
OutputBaseFilename=PhongThuAm-Setup-x64
LicenseFile=..\bundle\Terms.txt
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\studio\PhongThuAm.exe
SetupLogging=yes
[Files]
Source: "..\bundle\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{userprograms}\Phòng thu âm Việt"; Filename: "{app}\studio\PhongThuAm.exe"; WorkingDir: "{app}\studio"
Name: "{userdesktop}\Phòng thu âm Việt"; Filename: "{app}\studio\PhongThuAm.exe"; WorkingDir: "{app}\studio"
[Run]
Filename: "{app}\studio\PhongThuAm.exe"; WorkingDir: "{app}\studio"; Description: "Mở Phòng thu âm Việt"; Flags: nowait postinstall skipifsilent
