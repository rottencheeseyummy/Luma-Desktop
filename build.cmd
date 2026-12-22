@echo off
setlocal
pushd "%~dp0" || exit /b 1
dotnet publish Luma.csproj -c Release -r win-x64 --self-contained true -o dist --nologo -warnaserror -p:CopyRetryCount=1
if errorlevel 1 goto fail
powershell.exe -NoProfile -Command "$p=Start-Process -FilePath '.\dist\Luma.exe' -ArgumentList '--check' -PassThru; if (!$p.WaitForExit(60000)) { $p.Kill(); throw 'Check timeout' }; exit $p.ExitCode"
if errorlevel 1 goto fail
echo OK: %CD%\dist\Luma.exe
echo Test: %CD%\obj\check\report.txt
popd
exit /b 0
:fail
echo Build atau pengujian gagal. Periksa output di atas dan obj\check\report.txt.
popd
exit /b 1
