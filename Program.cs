//using System;
//using System.Collections.Generic;
//using System.Diagnostics;
//using System.Linq;
//using System.Runtime.InteropServices;
//using System.Text;
//using System.Threading.Tasks;

//namespace MinesweeperTool
//{
//    class Program
//    {
//        // Import fungsi dari Windows API
//        [DllImport("kernel32.dll")]
//        public static extern IntPtr OpenProcess(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);

//        [DllImport("kernel32.dll")]
//        public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

//        const int PROCESS_WM_READ = 0x0010;
//        const int BOARD_BASE_ADDR = 0x01005340; // Alamat yang kita temukan tadi

//        static void Main(string[] args)
//        {
//            // 1. Cari proses Minesweeper
//            Process[] processes = Process.GetProcessesByName("winmine");
//            if (processes.Length == 0)
//            {
//                Console.WriteLine("Jalankan Minesweeper terlebih dahulu!");
//                Console.ReadKey();
//                return;
//            }

//            IntPtr processHandle = OpenProcess(PROCESS_WM_READ, false, processes[0].Id);

//            // 2. Siapkan buffer untuk membaca (misal 32x16 byte untuk papan besar)
//            byte[] buffer = new byte[800];
//            int bytesRead = 0;

//            if (ReadProcessMemory(processHandle, (IntPtr)BOARD_BASE_ADDR, buffer, buffer.Length, out bytesRead))
//            {
//                Console.Clear();
//                Console.WriteLine("=== REAL-TIME MINE MAP ===");

//                // Kita looping berdasarkan perkiraan area papan (tinggi maks biasanya 16-20 baris)
//                for (int row = 0; row < 20; row++)
//                {
//                    bool rowHasData = false;
//                    for (int col = 0; col < 32; col++)
//                    {
//                        int index = (row * 32) + col;
//                        byte val = buffer[index];

//                        if (val == 0x8F) Console.Write("X "); // Bom
//                        else if (val == 0x0F) Console.Write(". "); // Kosong
//                        else if (val == 0x10) Console.Write("| "); // Tembok/Border
//                        else if (val == 0x0E) Console.Write("F "); // Flag
//                        else Console.Write("  "); // Memori lain (kosongkan saja agar grid rapi)

//                        if (val != 0) rowHasData = true;
//                    }
//                    Console.WriteLine();

//                    // Jika satu baris isinya 0 semua, berarti sudah lewat dari area papan
//                    if (!rowHasData && row > 10) break;
//                }
//            }
//            Console.ReadKey();
//        }
//    }
//}


using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Threading;

class MinesweeperDinamis
{
    // API Windows untuk akses memori dan posisi mouse
    [DllImport("kernel32.dll")]
    public static extern IntPtr OpenProcess(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll")]
    public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int dwSize, out int lpNumberOfBytesRead);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point lpPoint);

    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr hWnd, ref Point lpPoint);

    // Konstanta akses
    const int PROCESS_WM_READ = 0x0010;

    // Alamat Memori Statis (Minesweeper Win XP)
    const int ADDR_WIDTH = 0x01005334;
    const int ADDR_HEIGHT = 0x01005338;
    const int ADDR_BOARD = 0x01005340;

    static void Main()
    {
        Console.Title = "Minesweeper Dynamic Hover Analyzer";

        // 1. Cari proses game
        Process[] processes = Process.GetProcessesByName("winmine");
        if (processes.Length == 0)
        {
            Console.WriteLine("Error: Jalankan Minesweeper (winmine.exe) terlebih dahulu!");
            return;
        }

        Process gameProcess = processes[0];
        IntPtr processHandle = OpenProcess(PROCESS_WM_READ, false, gameProcess.Id);
        IntPtr hWnd = gameProcess.MainWindowHandle;

        Console.WriteLine("Raka Kuswanto");

        while (true)
        {
            // 2. Baca Ukuran Papan secara Dinamis (agar tetap bekerja jika user ganti level)
            int boardWidth = ReadInt(processHandle, (IntPtr)ADDR_WIDTH);
            int boardHeight = ReadInt(processHandle, (IntPtr)ADDR_HEIGHT);

            // 3. Lacak Posisi Mouse
            Point mousePos;
            GetCursorPos(out mousePos);
            ScreenToClient(hWnd, ref mousePos);

            // 4. Konversi Koordinat Pixel ke Grid (Offset: X+4, Y-39)
            // Menggunakan Math.Floor agar pembagian integer lebih akurat di area border
            int gridX = (int)Math.Floor((mousePos.X + 4) / 16.0);
            int gridY = (int)Math.Floor((mousePos.Y - 39) / 16.0);

            // 5. Validasi apakah mouse berada di dalam area grid yang sah
            if (gridX >= 1 && gridX <= boardWidth && gridY >= 1 && gridY <= boardHeight)
            {
                // Baca seluruh isi papan ke buffer
                byte[] boardData = new byte[800];
                int bytesRead;
                ReadProcessMemory(processHandle, (IntPtr)ADDR_BOARD, boardData, boardData.Length, out bytesRead);

                // Hitung index (Stride internal selalu 32 byte per baris)
                int index = (gridY * 32) + gridX;

                if (index < boardData.Length)
                {
                    byte cellValue = boardData[index];

                    Console.SetCursorPosition(0, 5);
                    string status = (cellValue == 0x8F) ? "!!! BOM !!!" : "AMAN       ";

                    if (cellValue == 0x8F)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.Title = "BE CAREFUL: MINE DETECTED!";
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Title = "Minesweeper Safe";
                    }

                    Console.WriteLine($"Grid Info: X={gridX}, Y={gridY} | Size: {boardWidth}x{boardHeight}");
                    Console.WriteLine($"Status   : {status}");
                    Console.WriteLine($"Raw Hex  : 0x{cellValue:X2}                          ");
                }
            }
            else
            {
                // Jika mouse di luar papan
                Console.SetCursorPosition(0, 5);
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.WriteLine("Mouse di luar area grid...                ");
                Console.WriteLine("                                          ");
            }

            Thread.Sleep(20); // Sampling rate 50Hz agar responsif tapi hemat CPU
        }
    }

    // Helper untuk membaca integer 4-byte dari memori
    static int ReadInt(IntPtr hProcess, IntPtr address)
    {
        byte[] buffer = new byte[4];
        int bytesRead;
        ReadProcessMemory(hProcess, address, buffer, 4, out bytesRead);
        return BitConverter.ToInt32(buffer, 0);
    }
}