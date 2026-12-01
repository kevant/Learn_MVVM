using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace console_reader
{
    internal class Program
    {
        const int STD_OUTPUT_HANDLE = -11;
        const uint ATTACH_PARENT_PROCESS = 0xFFFFFFFF;

        [StructLayout(LayoutKind.Sequential)]
        public struct COORD
        {
            public short X;
            public short Y;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool ReadConsoleOutputCharacter(
            IntPtr hConsoleOutput,
            [Out] StringBuilder lpCharacter,
            uint nLength,
            COORD dwReadCoord,
            out uint lpNumberOfCharsRead);

        [StructLayout(LayoutKind.Sequential)]
        public struct SMALL_RECT
        {
            public short Left;
            public short Top;
            public short Right;
            public short Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CONSOLE_SCREEN_BUFFER_INFO
        {
            public COORD dwSize;
            public COORD dwCursorPosition;
            public ushort wAttributes;
            public SMALL_RECT srWindow;
            public COORD dwMaximumWindowSize;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetConsoleScreenBufferInfo(
            IntPtr hConsoleOutput,
            out CONSOLE_SCREEN_BUFFER_INFO lpConsoleScreenBufferInfo);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AttachConsole(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
        static extern bool FreeConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AllocConsole();

        public static string ReadLineFromBuffer(short rowIndex, short width = 120)
        {
            IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
            var buffer = new StringBuilder(width);
            var coord = new COORD { X = 0, Y = rowIndex };

            if (ReadConsoleOutputCharacter(handle, buffer, (uint)width, coord, out uint charsRead))
            {
                return buffer.ToString(0, (int)charsRead).TrimEnd();
            }
            return string.Empty;
        }

        public static string ReadLastLineFromBuffer(short rowffset = 0)
        {
            IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
            if (!GetConsoleScreenBufferInfo(handle, out CONSOLE_SCREEN_BUFFER_INFO info))
            {
                return string.Empty;
            }
            short width = info.dwSize.X;
            short cursorY = info.dwCursorPosition.Y;
            short row = (short)(cursorY - rowffset);
            row = Math.Max((short)0, row);

            var buffer = new StringBuilder(width);
            var coord = new COORD { X = 0, Y = row };

            if (ReadConsoleOutputCharacter(handle, buffer, (uint)width, coord, out uint charsRead))
            {
                return buffer.ToString(0, (int)charsRead).TrimEnd();
            }
            return string.Empty;
        }

        static string ReadOtherConsoleSafely(uint targetPid)
        {
            var psi = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath!, // Runs this same .exe
                Arguments = $"--read-worker {targetPid}",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true // Child starts with no console, leaving StdOut pipe intact
            };

            using var process = Process.Start(psi)!;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output;
        }

        static void Main(string[] args)
        {
            Console.WriteLine("start");

            // Save your own process ID before detaching
            uint myPid = (uint)Environment.ProcessId;
            string capturedText = string.Empty;

            Process? process = Process.GetProcessesByName("console_output").FirstOrDefault();
            uint pid = (uint)process?.Id;
            FreeConsole();

            try
            {
                if (AttachConsole(pid))
                {
                    IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
                    var buffer = new StringBuilder(120);
                    capturedText = ReadLastLineFromBuffer(1).TrimEnd();
                    FreeConsole();
                }
            }
            finally
            {
                // Reattach to your initial console
                // Try your own PID first; if launched from cmd/PowerShell, ATTACH_PARENT_PROCESS acts as fallback
                if (!AttachConsole(myPid) && !AttachConsole(ATTACH_PARENT_PROCESS))
                {
                    AllocConsole(); // Fallback: create a new console if the original closed
                }

                // Reset .NET's Console.Out stream so Console.WriteLine works again
                var standardOutput = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                Console.SetOut(standardOutput);
            }

            // parse string
            var index = capturedText.IndexOf(']');
            index += 2;
            string message = capturedText.Substring(index, capturedText.Length - index);
            Console.WriteLine(message);
        }
    }
}
