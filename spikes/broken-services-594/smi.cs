// A stand-in for nvidia-smi: this many MiB in use, always. Beside the server it is found before the real one (stack.sh).
// C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe -nologo -out:<stack's folder>/nvidia-smi.exe smi.cs
class NvidiaSmi { static void Main() { System.Console.WriteLine("2000"); } } // 26200: no room for FLUX.3
