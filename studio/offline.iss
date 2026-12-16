[Setup]
AppId=LongNgo.PhongThuAmViet.CPU
AppName=Phòng thu âm Việt - Long Ngo (bản thử nghiệm)
AppVersion=0.3.0
AppVerName=Phòng thu âm Việt - Long Ngo (bản thử nghiệm) 0.3.0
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
LicenseFile=..\bundle\studio\Terms.txt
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

[Messages]
SetupAppTitle=Cài đặt
SetupWindowTitle=Cài đặt - %1
ButtonBack=< Quay lại
ButtonNext=Tiếp tục >
ButtonInstall=Cài đặt
ButtonCancel=Hủy
ButtonFinish=Hoàn tất
ButtonBrowse=Chọn thư mục…
ButtonWizardBrowse=Chọn thư mục…
ButtonYes=Có
ButtonNo=Không
WizardLicense=Điều khoản sử dụng
LicenseLabel=Phiên bản 1.4 · Phòng thu âm Việt - Long Ngo
LicenseLabel3=Vui lòng đọc các điều khoản dưới đây. Chọn “Tôi đồng ý” để tiếp tục hoặc “Hủy” để thoát.
LicenseAccepted=Tôi đồng ý
LicenseNotAccepted=Tôi không đồng ý
WizardSelectDir=Thư mục cài đặt
SelectDirDesc=Chọn nơi lưu ứng dụng
SelectDirLabel3=Phần mềm sẽ được cài vào thư mục sau.
SelectDirBrowseLabel=Nhấn Tiếp tục để dùng thư mục này hoặc chọn một thư mục khác.
DiskSpaceMBLabel=Cần ít nhất [mb] MB dung lượng trống.
DiskSpaceGBLabel=Cần ít nhất [gb] GB dung lượng trống.
WizardReady=Sẵn sàng cài đặt
ReadyLabel1=Trình cài đặt đã sẵn sàng.
ReadyLabel2a=Nhấn Cài đặt để bắt đầu hoặc Quay lại để xem các lựa chọn.
ReadyLabel2b=Nhấn Cài đặt để bắt đầu.
ReadyMemoDir=Thư mục cài đặt
WizardInstalling=Đang cài đặt
InstallingLabel=Đang cài ứng dụng và mô hình tiếng Việt trên máy của bạn.
StatusExtractFiles=Đang giải nén…
FinishedHeadingLabel=Đã cài Phòng thu âm Việt
FinishedLabel=Bạn có thể mở ứng dụng từ màn hình nền hoặc menu Start.
ClickFinish=Chọn Hoàn tất để đóng trình cài đặt.
ExitSetupTitle=Hủy cài đặt
ExitSetupMessage=Bạn có muốn hủy cài đặt không?

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and (not WizardSilent) and WizardForm.LicenseAcceptedRadio.Checked then
    RegWriteStringValue(HKCU, 'Software\LongNgo\PhongThuAmViet', 'TermsHash',
      GetSHA256OfFile(ExpandConstant('{app}\studio\Terms.txt')));
end;
