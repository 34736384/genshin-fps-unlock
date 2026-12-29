using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using unlockfps_nc.Resources;
using unlockfps_nc.Utility;

namespace unlockfps_nc.Service
{
    // Must match IPCStatus in UnlockerStub/dllmain.cpp
    public enum IpcStatus : byte
    {
        None = 0,
        Error,
        Ready
    }

    /// <summary>
    /// Shared memory with the stub inside the game, and loading the stub into the game with a SetWindowsHookEx window hook.
    /// </summary>
    public sealed class IpcService(ConfigService configService) : IDisposable
    {
        private const string SharedMemoryName = @"Global\2DE95FDC-6AB7-4593-BFE6-760DD4AB422B";
        private const int SharedMemorySize = 4096;
        private const string StubResourceName = "UnlockerStub.dll";
        private static readonly TimeSpan StubTimeout = TimeSpan.FromSeconds(20);

        // IPCData layout in dllmain.cpp (struct aligned to 8)
        private const long StatusOffset = 0;      // int8, written by the stub
        private const long FramerateOffset = 4;   // int32
        private const long PowerSaveOffset = 8;   // bool
        private const long UseMobileUIOffset = 9; // bool
        private const long EnableBackgroundGamepadInputOffset = 10; // bool

        private readonly object _lock = new();
        private MemoryMappedFile? _sharedMemory;
        private MemoryMappedViewAccessor? _accessor;
        private IntPtr _stubModule = IntPtr.Zero;

        public IpcStatus Status
        {
            get
            {
                lock (_lock)
                    return _accessor == null ? IpcStatus.None : (IpcStatus)_accessor.ReadByte(StatusOffset);
            }
        }

        public string StubPath { get; } = Path.Combine(AppContext.BaseDirectory, StubResourceName);

        /// <summary>
        /// Opens the shared memory and publishes the current settings.
        /// Returns true if a stub is already running in the game (e.g. the unlocker was restarted while the game kept running).
        /// </summary>
        private bool Open()
        {
            lock (_lock) {
                _sharedMemory ??= MemoryMappedFile.CreateOrOpen(SharedMemoryName, SharedMemorySize, MemoryMappedFileAccess.ReadWrite);
                _accessor ??= _sharedMemory.CreateViewAccessor();
            }

            Update();
            return Status == IpcStatus.Ready;
        }

        /// <summary>Publishes the current settings. Does not touch the status field, which belongs to the stub.</summary>
        public void Update()
        {
            var config = configService.Config;
            lock (_lock) {
                if (_accessor == null)
                    return;

                _accessor.Write(FramerateOffset, config.FPSTarget);
                _accessor.Write(PowerSaveOffset, config.UsePowerSave);
                _accessor.Write(UseMobileUIOffset, config.UseMobileUI);
                _accessor.Write(EnableBackgroundGamepadInputOffset, config.EnableBackgroundGamepadInput);
            }
        }

        public void OnGameExit()
        {
            lock (_lock)
                _accessor?.Write(StatusOffset, 0);
        }

        /// <summary>
        /// Gets the stub running in the game: installs a WH_GETMESSAGE hook on the game's window thread so Windows loads the stub into the game.
        /// The stub pins itself, so the hook is removed again once it reports back.
        /// </summary>
        public bool Attach(IntPtr gameWindow, Process process)
        {
            if (Open())
                return true;

            lock (_lock)
                _accessor!.Write(StatusOffset, 0);

            ExtractStub();

            if (_stubModule == IntPtr.Zero) {
                _stubModule = Native.LoadLibrary(StubPath);
                if (_stubModule == IntPtr.Zero) {
                    ShowError(string.Format(Strings.StubLoadFailedFormat, ProcessUtils.LastErrorText()));
                    return false;
                }
            }

            var stubWndProc = Native.GetProcAddress(_stubModule, "WndProc");
            var threadId = Native.GetWindowThreadProcessId(gameWindow, out _);
            if (stubWndProc == IntPtr.Zero || threadId == 0) {
                ShowError(Strings.StubHookResolveFailed);
                return false;
            }

            var hook = Native.SetWindowsHookEx(Native.WH_GETMESSAGE, stubWndProc, _stubModule, threadId);
            if (hook == IntPtr.Zero) {
                ShowError(string.Format(Strings.WindowHookFailedFormat, ProcessUtils.LastErrorText()));
                return false;
            }

            try {
                // wake the thread so it runs the hook (and loads the stub) right away
                if (!Native.PostThreadMessage(threadId, Native.WM_NULL, IntPtr.Zero, IntPtr.Zero)) {
                    ShowError(string.Format(Strings.PostMessageFailedFormat, ProcessUtils.LastErrorText()));
                    return false;
                }

                return WaitForStub(process);
            }
            finally {
                Native.UnhookWindowsHookEx(hook);
            }
        }

        /// <summary>Waits for the stub inside the game to report Ready or Error.</summary>
        private bool WaitForStub(Process process)
        {
            var stopwatch = Stopwatch.StartNew();
            while (true) {
                switch (Status) {
                    case IpcStatus.Ready:
                        return true;
                    case IpcStatus.Error:
                        return false; // the stub already showed the reason
                }

                if (process.HasExited)
                    return false;

                if (stopwatch.Elapsed > StubTimeout) {
                    ShowError(Strings.StubNoResponse);
                    return false;
                }

                Thread.Sleep(250);
            }
        }

        /// <summary>Writes the embedded stub next to the unlocker, unless an identical copy is already there.</summary>
        private void ExtractStub()
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(StubResourceName);
            if (stream == null)
                return;

            try {
                if (File.Exists(StubPath)) {
                    using var file = new FileStream(StubPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    if (file.Length == stream.Length && ContentEquals(stream, file))
                        return;
                }

                stream.Seek(0, SeekOrigin.Begin);
                using var output = new FileStream(StubPath, FileMode.Create, FileAccess.Write);
                stream.CopyTo(output);
            }
            catch (IOException) {
                // in use (loaded by this process or a running game): the loaded copy is what will be used anyway
            }
            catch (UnauthorizedAccessException) {
            }
        }

        private static bool ContentEquals(Stream a, Stream b)
        {
            a.Seek(0, SeekOrigin.Begin);
            Span<byte> bufferA = stackalloc byte[4096];
            Span<byte> bufferB = stackalloc byte[4096];
            while (true) {
                var readA = a.ReadAtLeast(bufferA, bufferA.Length, throwOnEndOfStream: false);
                var readB = b.ReadAtLeast(bufferB, bufferB.Length, throwOnEndOfStream: false);
                if (readA != readB || !bufferA[..readA].SequenceEqual(bufferB[..readB]))
                    return false;
                if (readA == 0)
                    return true;
            }
        }

        private static void ShowError(string message)
            => MessageBox.Show(message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);

        public void Dispose()
        {
            _accessor?.Dispose();
            _sharedMemory?.Dispose();
            if (_stubModule != IntPtr.Zero)
                Native.FreeLibrary(_stubModule);
        }
    }
}
