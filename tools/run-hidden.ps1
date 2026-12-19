# Runs a program on a separate, never-shown Windows desktop, so its window cannot cover the user's windows or take their
# focus. The program still renders real frames, so ScreenCapture works. To play the game yourself, run the .exe directly.
# Unity needs this even with -batchmode: it opens an invisible console window that takes the focus.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 <exe> [arguments passed to the exe...]
#
# Exit code: the program's own; 124 when it ran past the time limit and was closed; 2 when the exe is missing.
# The limit is 1800 seconds; set the environment variable RUN_HIDDEN_TIMEOUT to change it.
# The program is closed if this script is killed, so no invisible copy is left running.
#
# To get Unity's log on standard output write "-logFile stdout": PowerShell refuses the bare "-" of "-logFile -".
#
# No param() block on purpose: PowerShell would try to bind the program's own -arguments to it.

if ($args.Count -lt 1 -or -not (Test-Path -LiteralPath $args[0] -PathType Leaf)) {
    [Console]::Error.WriteLine("run-hidden: program not found: $($args[0])")
    exit 2
}
$exe = (Resolve-Path -LiteralPath $args[0]).ProviderPath
for ($i = 2; $i -lt $args.Count; $i++) { if ($args[$i - 1] -eq '-logFile' -and $args[$i] -eq 'stdout') { $args[$i] = '-' } }
$rest = @($args | Select-Object -Skip 1 | ForEach-Object { if ("$_" -match '\s' -or "$_" -eq '') { '"' + $_ + '"' } else { "$_" } }) -join ' '
$limit = if ($env:RUN_HIDDEN_TIMEOUT) { [int]$env:RUN_HIDDEN_TIMEOUT } else { 1800 }

Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

public static class HiddenDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int cb; public string reserved, desktop, title;
        public int x, y, xSize, ySize, xChars, yChars, fill, flags;
        public short show, reserved2Size; public IntPtr reserved2, stdIn, stdOut, stdErr;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process, thread; public int pid, tid; }

    [StructLayout(LayoutKind.Sequential)]
    struct JobLimits // JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public long processTime, jobTime; public uint flags; public UIntPtr minSet, maxSet; public uint activeProcesses;
        public UIntPtr affinity; public uint priority, scheduling;
        public ulong io1, io2, io3, io4, io5, io6;
        public UIntPtr processMemory, jobMemory, peakProcess, peakJob;
    }

    const uint GenericAll = 0x10000000, CreateSuspended = 0x4, KillOnJobClose = 0x2000, HandleInherit = 1;
    const int ExtendedLimitInformation = 9, TimedOut = 124, UseStdHandles = 0x100;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcess(string app, StringBuilder command, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr environment, string folder, ref StartupInfo startup, out ProcessInfo info);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateJobObject(IntPtr security, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits limits, int size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
    [DllImport("kernel32.dll")] static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
    [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out int code);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    static IntPtr Inheritable(int which)
    {
        IntPtr handle = GetStdHandle(which);
        SetHandleInformation(handle, HandleInherit, HandleInherit);
        return handle;
    }

    public static int Run(string exe, string arguments, string folder, int seconds)
    {
        string name = "ClaudeHidden" + System.Diagnostics.Process.GetCurrentProcess().Id;
        IntPtr desktop = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new Win32Exception();
        IntPtr job = CreateJobObject(IntPtr.Zero, null);
        try
        {
            var limits = new JobLimits { flags = KillOnJobClose };
            if (!SetInformationJobObject(job, ExtendedLimitInformation, ref limits, Marshal.SizeOf(typeof(JobLimits))))
                throw new Win32Exception();

            var startup = new StartupInfo { desktop = "winsta0\\" + name };
            startup.cb = Marshal.SizeOf(typeof(StartupInfo));
            startup.flags = UseStdHandles; // so that Unity's "-logFile -" still reaches the caller
            startup.stdIn = Inheritable(-10); startup.stdOut = Inheritable(-11); startup.stdErr = Inheritable(-12);
            ProcessInfo info;
            if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + arguments), IntPtr.Zero, IntPtr.Zero, true,
                    CreateSuspended, IntPtr.Zero, folder, ref startup, out info)) throw new Win32Exception();
            try
            {
                if (!AssignProcessToJobObject(job, info.process))
                {
                    var error = new Win32Exception();
                    TerminateProcess(info.process, 1);
                    throw error;
                }
                ResumeThread(info.thread);
                if (WaitForSingleObject(info.process, (uint)seconds * 1000) != 0) return TimedOut; // closing the job ends it
                int code;
                GetExitCodeProcess(info.process, out code);
                // A normal exit leaves helpers alone: Unity's licensing client is shared with other running editors.
                limits.flags = 0;
                SetInformationJobObject(job, ExtendedLimitInformation, ref limits, Marshal.SizeOf(typeof(JobLimits)));
                return code;
            }
            finally { CloseHandle(info.thread); CloseHandle(info.process); }
        }
        finally { CloseHandle(job); CloseDesktop(desktop); }
    }
}
'@

$code = [HiddenDesktop]::Run($exe, $rest, (Get-Location).ProviderPath, $limit)
if ($code -eq 124) { [Console]::Error.WriteLine("run-hidden: closed after $limit seconds") }
exit $code
