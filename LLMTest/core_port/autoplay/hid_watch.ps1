# Research diagnostic: watch for the moment an HID device stops answering string queries (the state in which a Unity
# player hangs at quit, see LLMTest/docs/2026-12-03-planner-out-of-process-design.md 12.6).
# Every -IntervalSeconds it runs a tiny probe program (built once from the C# below) that asks each HID interface for its
# attributes and strings with a timeout. While all answer it only keeps a short rolling history: which program was in
# front and which programs appeared or went away. When a device does not answer it writes that moment to watch.txt with
# the history, recently started programs, the state of keyboard-security services and drivers, recent system events,
# and stops. The probe process that hit the stuck device cannot exit until the device is unplugged and plugged back.
# Window titles and command lines are not recorded, only program names.
# usage: hid_watch.ps1 -Out <folder> [-IntervalSeconds 30] [-MaxHours 12]
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$IntervalSeconds = 30,
    [int]$MaxHours = 12,
    [string]$WorkFolder = (Join-Path $env:TEMP "ProjectL_HidWatch")    # the probe program and its temporary output
)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$log = Join-Path $Out "watch.txt"
$utf8 = New-Object System.Text.UTF8Encoding($false)
function Add-Line($text) { [System.IO.File]::AppendAllText($log, ("{0:yyyy-MM-dd HH:mm:ss} {1}`n" -f (Get-Date), $text), $utf8) }

$source = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
public static class ResearchHidProbeProgram
{
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle device, ref Attributes attributes);
    [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetManufacturerString(SafeFileHandle device, StringBuilder buffer, int length);
    [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle device, StringBuilder buffer, int length);
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref InterfaceData data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, int size, out int required, IntPtr info);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort VendorId; public ushort ProductId; public ushort Version; }
    [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid Guid; public int Flags; public IntPtr Reserved; }

    static List<string> Paths()
    {
        var paths = new List<string>();
        Guid guid; HidD_GetHidGuid(out guid);
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
        try
        {
            for (int index = 0; ; index++)
            {
                var data = new InterfaceData(); data.Size = Marshal.SizeOf(typeof(InterfaceData));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data)) break;
                int required; SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out required, IntPtr.Zero);
                IntPtr detail = Marshal.AllocHGlobal(required);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(set, ref data, detail, required, out required, IntPtr.Zero)) paths.Add(Marshal.PtrToStringUni(IntPtr.Add(detail, 4)));
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return paths;
    }

    static string Probe(string path, int timeoutMilliseconds)
    {
        string step = "open"; string result = null;
        var worker = new Thread(delegate()
        {
            var watch = Stopwatch.StartNew();
            using (SafeFileHandle device = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (device.IsInvalid) { result = "cannot open (error " + Marshal.GetLastWin32Error() + ")"; return; }
                step = "attributes"; var attributes = new Attributes(); attributes.Size = Marshal.SizeOf(typeof(Attributes));
                HidD_GetAttributes(device, ref attributes);
                step = "manufacturer string"; var maker = new StringBuilder(256); bool m = HidD_GetManufacturerString(device, maker, 512);
                step = "product string"; var product = new StringBuilder(256); bool p = HidD_GetProductString(device, product, 512);
                result = "VID " + attributes.VendorId.ToString("X4") + " PID " + attributes.ProductId.ToString("X4") +
                         " maker [" + (m ? maker.ToString() : "-") + "] product [" + (p ? product.ToString() : "-") + "] ms " + watch.ElapsedMilliseconds;
            }
        });
        worker.IsBackground = true;
        worker.Start();
        if (worker.Join(timeoutMilliseconds)) return result;
        return "NO ANSWER after " + timeoutMilliseconds + " ms, stuck in: " + step;
    }

    public static int Main(string[] args)
    {
        int timeout = args.Length > 0 ? int.Parse(args[0]) : 3000;
        List<string> paths = Paths();
        int bad = 0;
        Console.WriteLine("interfaces " + paths.Count + " at " + DateTime.Now.ToString("HH:mm:ss"));
        foreach (string path in paths)
        {
            string name = path;
            int a = path.IndexOf("hid#", StringComparison.OrdinalIgnoreCase);
            if (a >= 0) { int b = path.IndexOf('#', a + 4); if (b > a) name = path.Substring(a + 4, b - a - 4); }
            string answer = Probe(path, timeout);
            if (answer.StartsWith("NO ANSWER")) bad++;
            Console.WriteLine(name.PadRight(38) + " " + answer);
            Console.Out.Flush();
        }
        Console.WriteLine("finished, no answer from " + bad);
        Console.Out.Flush();
        return bad;
    }
}
'@
New-Item -ItemType Directory -Force $WorkFolder | Out-Null
$exe = Join-Path $WorkFolder "hid_probe.exe"
if (-not (Test-Path $exe)) { Add-Type -TypeDefinition $source -OutputAssembly $exe -OutputType ConsoleApplication }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ResearchForeground
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    public static int ProcessId() { uint id; GetWindowThreadProcessId(GetForegroundWindow(), out id); return (int)id; }
}
'@

function Read-Shared($path) {
    if (-not (Test-Path $path)) { return "" }
    $stream = New-Object System.IO.FileStream($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try { $reader = New-Object System.IO.StreamReader($stream); return $reader.ReadToEnd() } finally { $stream.Dispose() }
}

$known = @{}
foreach ($q in Get-Process) { $known[$q.Id] = $q.ProcessName }
$history = New-Object System.Collections.Generic.Queue[string]
$deadline = (Get-Date).AddHours($MaxHours)
$cycle = 0
Add-Line "watch started: every $IntervalSeconds s, up to $MaxHours h, probe $exe"
while ((Get-Date) -lt $deadline) {
    $cycle++
    $file = Join-Path $WorkFolder ("probe_{0:yyyyMMdd_HHmmss}.txt" -f (Get-Date))
    $child = Start-Process -FilePath $exe -ArgumentList "3000" -RedirectStandardOutput $file -WindowStyle Hidden -PassThru
    $exited = $child.WaitForExit(30000)
    $text = Read-Shared $file
    $bad = (-not $exited) -or ($text -cmatch "NO ANSWER after")

    $now = @{}; $new = @(); $gone = @()
    foreach ($q in Get-Process) { $now[$q.Id] = $q.ProcessName; if (-not $known.ContainsKey($q.Id)) { $new += $q.ProcessName } }
    foreach ($id in $known.Keys) { if (-not $now.ContainsKey($id)) { $gone += $known[$id] } }
    $known = $now
    $front = ""
    try { $front = (Get-Process -Id ([ResearchForeground]::ProcessId()) -ErrorAction Stop).ProcessName } catch { }
    $new = @($new | Where-Object { $_ -ne "hid_probe" -and $_ -ne "conhost" })
    $gone = @($gone | Where-Object { $_ -ne "hid_probe" -and $_ -ne "conhost" })
    $entry = "{0:HH:mm:ss} front={1} new=[{2}] gone=[{3}]" -f (Get-Date), $front, (($new | Sort-Object -Unique) -join ","), (($gone | Sort-Object -Unique) -join ",")
    $history.Enqueue($entry)
    while ($history.Count -gt 40) { [void]$history.Dequeue() }

    if ($bad) {
        Add-Line "ONSET: a device did not answer (probe exited: $exited)"
        foreach ($line in ($text -split "`r?`n")) { if ($line.Trim() -ne "") { Add-Line ("  probe: " + $line) } }
        Add-Line "history (oldest first; front = program in front, new/gone = programs that appeared/went away since the previous check):"
        foreach ($h in $history) { Add-Line ("  " + $h) }
        Add-Line "programs started in the last 10 minutes:"
        $since = (Get-Date).AddMinutes(-10)
        $recent = @()
        foreach ($q in Get-Process) { $start = $null; try { $start = $q.StartTime } catch { }; if ($start -and $start -gt $since -and $q.ProcessName -notmatch "^(hid_probe|conhost)$") { $recent += [pscustomobject]@{ Name = $q.ProcessName; Start = $start } } }
        foreach ($g in ($recent | Group-Object Name | Sort-Object { ($_.Group | Measure-Object Start -Minimum).Minimum })) { $times = ($g.Group | Sort-Object Start | ForEach-Object { $_.Start.ToString("HH:mm:ss") }) -join " "; Add-Line ("  {0} x{1}: {2}" -f $g.Name, $g.Count, $times) }
        Add-Line "communication / security programs running (with start time):"
        $watched = @()
        foreach ($q in (Get-Process | Where-Object { $_.ProcessName -match "Discord|ms-teams|Teams|KakaoTalk|Zoom|nos|npk|veraport|delfino|AnySign|INISAFE|CrossEX|ASDSvc|StSess|Interezen|IPinside|TouchEn|Raon|chrome|msedge|whale|firefox" })) { $start = $null; try { $start = $q.StartTime } catch { }; $watched += [pscustomobject]@{ Name = $q.ProcessName; Start = $start } }
        foreach ($g in ($watched | Group-Object Name | Sort-Object Name)) { $starts = @($g.Group | Where-Object { $_.Start } | Sort-Object Start); $span = if ($starts.Count -gt 0) { "first {0:MM-dd HH:mm:ss}, latest {1:MM-dd HH:mm:ss}" -f $starts[0].Start, $starts[-1].Start } else { "start time not readable" }; Add-Line ("  {0} x{1}: {2}" -f $g.Name, $g.Count, $span) }
        Add-Line "services and drivers:"
        foreach ($s in (Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -match "nossvc|SafeTransactionSVC|Interezen|WizveraPMSvc|INISAFEClientManager|CrossEX|AnySign" })) { Add-Line ("  service {0} {1}" -f $s.Name, $s.Status) }
        foreach ($d in (Get-CimInstance Win32_SystemDriver -ErrorAction SilentlyContinue | Where-Object { $_.Name -match "^(nosku|noskp|np_ck64s|Mkd2Nadr|Mkd3kfNt|JRSUKD25|TKCtrl|kbdhid|HidUsb)$" })) { Add-Line ("  driver {0} {1}" -f $d.Name, $d.State) }
        Add-Line "system events in the last 10 minutes:"
        foreach ($e in (Get-WinEvent -FilterHashtable @{ LogName = "System"; StartTime = $since } -ErrorAction SilentlyContinue | Sort-Object TimeCreated)) { $m = ($e.Message -replace "\s+", " "); if ($m.Length -gt 140) { $m = $m.Substring(0, 140) }; Add-Line ("  {0:HH:mm:ss} {1} #{2}: {3}" -f $e.TimeCreated, $e.ProviderName, $e.Id, $m) }
        Add-Line "watch stopped. Unplug the device and plug it back to release the stuck probe (and any stuck game process)."
        Write-Host "ONSET at $(Get-Date -Format HH:mm:ss); see $log"
        exit 0
    }
    Remove-Item $file -ErrorAction SilentlyContinue
    if ($cycle -eq 1 -or $cycle % 20 -eq 0) { Add-Line ("ok: all answered (check $cycle), front=$front") }
    Start-Sleep -Seconds $IntervalSeconds
}
Add-Line "watch ended: no onset in $MaxHours h"
Write-Host "no onset in $MaxHours h; see $log"
