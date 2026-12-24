# Makes installers that install nothing, to try the offline page with. They write no file and no key; they wait, and give a code back.
# Usage: pwsh tools\test-setups.ps1 [-Remove]
param([string]$Programs = "$PSScriptRoot\..\artifacts\Programs", [switch]$Remove)
$ErrorActionPreference = 'Stop'
# Category, name, kind, seconds, code: 0 done, 3010 needs a restart, 1603 failed
$all = @(
    @('Media', 'Dreams Test Player', 'Inno', 5, 0), @('Tools', 'Dreams Test Tools', 'Nsis', 4, 0), @('Gaming', 'Dreams Test Game', 'Inno', 8, 0),
    @('Office', 'Dreams Test Office', 'Own', 5, 3010), @('Utilities', 'Dreams Test Window', 'None', 4, 0), @('System', 'Dreams Test Failure', 'Nsis', 3, 1603))
if ($Remove) { foreach ($s in $all) { foreach ($e in 'exe', 'args.txt') { $f = "$Programs\$($s[0])\$($s[1]).$e"; if (Test-Path $f) { Remove-Item $f } } }; 'Removed.'; return }
$source = Join-Path ([IO.Path]::GetTempPath()) 'dreams-test-setup.cs'
foreach ($s in $all) {
    # What Dreams looks for in a file to know its maker
    $mark = switch ($s[2]) { 'Inno' { 'static class Mark { public static string Of = "Inno Setup"; }' } 'Nsis' { 'static class Nullsoft { }' } default { '' } }
    Set-Content $source -Encoding UTF8 -Value @"
using System; using System.Drawing; using System.Threading; using System.Windows.Forms;
$mark
static class Setup
{
    [STAThread] static int Main(string[] args)
    {
        if (args.Length > 0) { Thread.Sleep($($s[3]) * 1000); return $($s[4]); }
        Application.EnableVisualStyles();
        var window = new Form { Text = "$($s[1])", ClientSize = new Size(420, 130), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen, Font = new Font("Segoe UI", 9f) };
        var words = new Label { Text = "This is a test. Nothing is installed.", AutoSize = true, Location = new Point(20, 20) };
        var bar = new ProgressBar { Location = new Point(20, 48), Size = new Size(380, 18), Maximum = $($s[3]) * 10 };
        var done = new Button { Text = "Finish", Enabled = false, Location = new Point(310, 84), Size = new Size(90, 28), DialogResult = DialogResult.OK };
        var beat = new System.Windows.Forms.Timer { Interval = 100 };
        beat.Tick += delegate { if (bar.Value < bar.Maximum) { bar.Value++; return; } beat.Stop(); words.Text = "Finished. Nothing was installed."; done.Enabled = true; };
        window.Controls.AddRange(new Control[] { words, bar, done });
        window.AcceptButton = done;
        beat.Start();
        return window.ShowDialog() == DialogResult.OK ? $($s[4]) : 1602;
    }
}
"@
    $to = "$Programs\$($s[0])"
    New-Item -ItemType Directory -Force $to | Out-Null
    $icon = (Get-ChildItem "$PSScriptRoot\..\src\Dreams.App\Assets" -Filter *.ico | Select-Object -First 1).FullName
    & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:winexe /optimize "/win32icon:$icon" "/out:$to\$($s[1]).exe" $source
    if ($LASTEXITCODE) { throw "$($s[1]) was not made." }
    if ($s[2] -eq 'Own') { Set-Content "$to\$($s[1]).args.txt" '/quiet' }
}
Remove-Item $source
Get-ChildItem $Programs -Recurse -Filter 'Dreams Test*' | Select-Object Name, Length
