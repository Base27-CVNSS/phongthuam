@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
type ..\DIEU-KHOAN.md
choice /C YN /M "Dong y dieu khoan su dung (Y/N)"
if errorlevel 2 exit /b 1
py -3.12 -m venv env || goto fail
env\Scripts\python -m pip install --only-binary=:all: -r requirements.txt || goto fail
set "HF_HOME=%CD%\models"
env\Scripts\python -X utf8 ..\scripts\fetch_models.py || goto fail
env\Scripts\python -I -X utf8 test.py --real || goto fail
start "" PhongThuAm.exe
exit /b 0
:fail
echo Khong the cai dat. Hay kiem tra Python 3.12 x64 va ket noi mang.
pause
exit /b 1
