using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

/// <summary>Derleme aracı: temalar.hlsl içindeki her sahneyi önceden derler; program açılırken derleyiciyi belleğe yüklemek zorunda kalmaz.</summary>
static class Golge
{
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    static extern int D3DCompile(byte[] src, IntPtr size, string name, IntPtr defs, IntPtr inc, string entry, string target, uint f1, uint f2, out IBlob code, out IBlob errors);

    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBlob { [PreserveSig] IntPtr Data(); [PreserveSig] IntPtr Size(); }

    static int Main(string[] a) // Golge temalar.hlsl <çıktı klasörü>
    {
        byte[] src = File.ReadAllBytes(a[0]);
        MatchCollection found = Regex.Matches(File.ReadAllText(a[0]), @"^float4 (\w+)\([^)]*\) : (SV_Target|SV_Position)", RegexOptions.Multiline);
        var all = new Match[found.Count];
        found.CopyTo(all, 0);
        int bad = 0;
        Parallel.ForEach(all, delegate(Match m)
        {
            string entry = m.Groups[1].Value;
            IBlob code, err;
            int hr = D3DCompile(src, (IntPtr)src.Length, null, IntPtr.Zero, IntPtr.Zero, entry, m.Groups[2].Value == "SV_Target" ? "ps_5_0" : "vs_5_0", 1 << 15, 0, out code, out err);
            if (hr < 0)
            {
                bad++;
                Console.WriteLine(entry + " derlenemedi: " + (err == null ? hr.ToString("X8") : Marshal.PtrToStringAnsi(err.Data())));
                return;
            }
            var b = new byte[(int)code.Size()];
            Marshal.Copy(code.Data(), b, 0, b.Length);
            File.WriteAllBytes(Path.Combine(a[1], entry), b);
        });
        return bad;
    }
}
