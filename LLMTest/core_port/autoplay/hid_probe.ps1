# Research diagnostic: ask every present HID device interface for its attributes and strings (read only), each with a
# timeout, and report which ones answer and how long they take. A device that does not answer is the kind of device that
# blocks Unity's native HID thread. Run in its own process: a query stuck in a driver cannot be cancelled.
param([int]$TimeoutMilliseconds = 3000)
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
public static class ResearchHidProbe
{
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle device, ref Attributes attributes);
    [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetManufacturerString(SafeFileHandle device, StringBuilder buffer, int length);
    [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle device, StringBuilder buffer, int length);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, out Caps caps);
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref InterfaceData data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, int size, out int required, IntPtr info);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort VendorId; public ushort ProductId; public ushort Version; }
    [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid Guid; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage; public ushort UsagePage; public ushort InputLength; public ushort OutputLength; public ushort FeatureLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved; public ushort a, b, c, d, e, f, g, h, i, j; }

    public static List<string> Paths()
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

    // One query on its own thread. Returns the text of the step it finished, or which step it was in when time ran out.
    public static string Probe(string path, int timeoutMilliseconds)
    {
        string step = "open"; string result = null; var times = new List<string>();
        var worker = new Thread(() =>
        {
            var watch = Stopwatch.StartNew();
            using (SafeFileHandle device = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (device.IsInvalid) { result = "cannot open (error " + Marshal.GetLastWin32Error() + ")"; return; }
                step = "attributes"; var attributes = new Attributes(); attributes.Size = Marshal.SizeOf(typeof(Attributes));
                HidD_GetAttributes(device, ref attributes); times.Add("attr " + watch.ElapsedMilliseconds); watch.Restart();
                step = "caps"; string usage = "?"; IntPtr data;
                if (HidD_GetPreparsedData(device, out data)) { Caps caps; HidP_GetCaps(data, out caps); usage = caps.UsagePage.ToString("X") + ":" + caps.Usage.ToString("X"); HidD_FreePreparsedData(data); }
                times.Add("caps " + watch.ElapsedMilliseconds); watch.Restart();
                step = "manufacturer string"; var maker = new StringBuilder(256); bool m = HidD_GetManufacturerString(device, maker, 512);
                times.Add("maker " + watch.ElapsedMilliseconds); watch.Restart();
                step = "product string"; var product = new StringBuilder(256); bool p = HidD_GetProductString(device, product, 512);
                times.Add("product " + watch.ElapsedMilliseconds);
                result = "VID " + attributes.VendorId.ToString("X4") + " PID " + attributes.ProductId.ToString("X4") + " usage " + usage +
                         " maker [" + (m ? maker.ToString() : "-") + "] product [" + (p ? product.ToString() : "-") + "] ms(" + string.Join(", ", times) + ")";
            }
        });
        worker.IsBackground = true;
        worker.Start();
        if (worker.Join(timeoutMilliseconds)) return result;
        return "NO ANSWER after " + timeoutMilliseconds + " ms, stuck in: " + step + " (done: " + string.Join(", ", times) + ")";
    }
}
"@
$paths = [ResearchHidProbe]::Paths()
Write-Host "HID device interfaces present: $($paths.Count) at $(Get-Date -Format HH:mm:ss)"
foreach ($path in $paths) {
    $short = $path
    if ($path -match "hid#([^#]+)#") { $short = $Matches[1] }
    $answer = [ResearchHidProbe]::Probe($path, $TimeoutMilliseconds)
    Write-Host ("{0,-38} {1}" -f $short, $answer)
}
Write-Host "probe finished"
