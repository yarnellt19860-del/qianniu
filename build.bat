@echo off
chcp 65001 >nul
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo 未找到 .NET 4.0 编译器: %CSC%
    pause
    exit /b 1
)

echo 正在编译千牛食品客服快捷回复助手...
"%CSC%" /nologo /target:winexe /utf8output /optimize+ /out:"千牛食品客服助手.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll Program.cs Models.cs Win32Helper.cs PhraseEditDialog.cs MainForm.cs

if errorlevel 1 (
    echo 编译失败，请检查错误信息。
    pause
    exit /b 1
)

echo 编译成功！生成文件：千牛食品客服助手.exe
