# Builds "Ram Cleaner.exe" with the .NET Framework compiler that ships with Windows.
# Regenerate assets first if needed: see tools/make_frames.py and tools/make_icon.py.
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu `
    "/out:$PSScriptRoot\Ram Cleaner.exe" `
    "/win32icon:$PSScriptRoot\assets\ram.ico" `
    "/resource:$PSScriptRoot\assets\frames.bin,frames.bin" `
    "/resource:$PSScriptRoot\assets\music.wav,music.wav" `
    "/lib:$fw\WPF" `
    /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "$PSScriptRoot\src\Program.cs"
