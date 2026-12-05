using System.Runtime.InteropServices;
using System.Text;

namespace unlockfps_nc.Utility
{
    internal static class ProcessUtils
    {
        public const string UnityWindowClass = "UnityWndClass";

        public static string GetProcessPath(IntPtr hProcess)
        {
            if (hProcess == IntPtr.Zero)
                return string.Empty;

            var sb = new StringBuilder(1024);
            var bufferSize = (uint)sb.Capacity;
            return Native.QueryFullProcessImageName(hProcess, 0, sb, ref bufferSize) ? sb.ToString() : string.Empty;
        }

        /// <summary>Finds the Unity game window of a process (other top-level windows such as IME or SDK windows are skipped).</summary>
        public static IntPtr FindUnityWindow(int processId)
        {
            var windowHandle = IntPtr.Zero;
            var className = new StringBuilder(256);

            Native.EnumWindows((hWnd, _) =>
            {
                Native.GetWindowThreadProcessId(hWnd, out var pid);
                if (pid != processId)
                    return true;

                Native.GetClassName(hWnd, className, className.Capacity);
                if (className.ToString() != UnityWindowClass)
                    return true;

                windowHandle = hWnd;
                return false;
            }, IntPtr.Zero);

            return windowHandle;
        }

        /// <summary>
        /// Loads a DLL into the target process with CreateRemoteThread(LoadLibraryW) and waits for it.
        /// Returns false if any step fails or the remote LoadLibraryW returned NULL.
        /// </summary>
        public static bool InjectDll(IntPtr processHandle, string dllPath, out string error)
        {
            error = string.Empty;
            Native.RtlAdjustPrivilege(Native.SE_DEBUG_PRIVILEGE, true, false, out _);

            // kernel32 is mapped at the same address in every process of a boot session
            var loadLibrary = Native.GetProcAddress(Native.GetModuleHandle("kernel32.dll"), "LoadLibraryW");
            if (loadLibrary == IntPtr.Zero) {
                error = $"GetProcAddress(LoadLibraryW) failed {LastErrorText()}";
                return false;
            }

            var bytes = Encoding.Unicode.GetBytes(dllPath + '\0');
            var remoteVa = Native.VirtualAllocEx(processHandle, IntPtr.Zero, (UIntPtr)bytes.Length,
                AllocationType.COMMIT | AllocationType.RESERVE, MemoryProtection.READWRITE);
            if (remoteVa == IntPtr.Zero) {
                error = $"VirtualAllocEx failed {LastErrorText()}";
                return false;
            }

            try {
                if (!Native.WriteProcessMemory(processHandle, remoteVa, bytes, bytes.Length, out _)) {
                    error = $"WriteProcessMemory failed {LastErrorText()}";
                    return false;
                }

                var thread = Native.CreateRemoteThread(processHandle, IntPtr.Zero, 0, loadLibrary, remoteVa, 0, out _);
                if (thread == IntPtr.Zero) {
                    error = $"CreateRemoteThread failed {LastErrorText()}";
                    return false;
                }

                try {
                    Native.WaitForSingleObject(thread, Native.INFINITE);
                    // the exit code is the low 32 bits of the returned HMODULE, 0 means LoadLibraryW failed
                    if (!Native.GetExitCodeThread(thread, out var exitCode) || exitCode == 0) {
                        error = "LoadLibraryW failed inside the game process";
                        return false;
                    }
                    return true;
                }
                finally {
                    Native.CloseHandle(thread);
                }
            }
            finally {
                Native.VirtualFreeEx(processHandle, remoteVa, UIntPtr.Zero, AllocationType.RELEASE);
            }
        }

        public static bool IsWindowDrawing(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !Native.IsWindowVisible(hWnd))
                return false;

            Native.RedrawWindow(hWnd, IntPtr.Zero, IntPtr.Zero, 0x122); // RDW_INTERNALPAINT | RDW_NOERASE | RDW_UPDATENOW
            Native.UpdateWindow(hWnd);

            var hdc = Native.GetDC(hWnd);
            if (hdc == IntPtr.Zero)
                return false;

            Native.ReleaseDC(hWnd, hdc);
            return true;
        }

        public static string LastErrorText()
            => $"({Marshal.GetLastPInvokeError()}){Environment.NewLine}{Marshal.GetLastPInvokeErrorMessage()}";
    }
}
