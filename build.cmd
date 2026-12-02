@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "petcompiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%petcompiler%" (
  echo Windows .NET Framework 4.x C# compiler is required.
  popd
  exit /b 1
)
if not exist "tools\PackArt.exe" (
  "%petcompiler%" /nologo /codepage:65001 /langversion:5 /optimize+ /target:exe /platform:anycpu /out:tools\PackArt.exe /r:System.Drawing.dll tools\PackArt.cs
  if errorlevel 1 (
    popd
    exit /b 1
  )
)
"tools\PackArt.exe" "%CD%"
if errorlevel 1 (
  popd
  exit /b 1
)
"%petcompiler%" /nologo /codepage:65001 /langversion:5 /optimize+ /target:winexe /platform:anycpu /out:Lumi.exe /win32manifest:Lumi.manifest /win32icon:lumi.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll @art.rsp *.cs
set "buildresult=%errorlevel%"
if "%buildresult%"=="0" echo Built Lumi.exe
popd
exit /b %buildresult%
