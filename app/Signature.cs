using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SantaKitApp
{
    /// <summary>A signed app only takes updates that the same publisher signed, so a stolen GitHub account is not enough to reach players.</summary>
    public static class Signature
    {
        public static void SamePublisher(string now, string newer)
        {
            var mine = Publisher(now);
            if (mine == null) return; // built without a certificate: the checksum has to do
            if (Publisher(newer) != mine || !Valid(newer)) throw new InvalidDataException("The update is not signed by " + mine + ", so it was not installed.");
        }

        static string Publisher(string file)
        {
            try { return new X509Certificate2(X509Certificate.CreateFromSignedFile(file)).GetNameInfo(X509NameType.SimpleName, false); }
            catch (CryptographicException) { return null; }
        }

        // ---- Windows' own check of the signature ----
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class FileInfo { public int Size = Marshal.SizeOf(typeof(FileInfo)); public string Path; public IntPtr Handle, Subject; }

        [StructLayout(LayoutKind.Sequential)]
        class Data
        {
            public int Size = Marshal.SizeOf(typeof(Data));
            public IntPtr Policy, Sip;
            public int Ui = 2, Revocation = 0, Choice = 1; // no windows, no revocation lookup, a file
            public IntPtr File;
            public int State = 0;
            public IntPtr StateData, Url;
            public int Flags = 0x1000, Context = 0; // do not go online
            public IntPtr Settings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr window, [MarshalAs(UnmanagedType.LPStruct)] Guid action, Data data);

        public static bool Valid(string file)
        {
            var info = new FileInfo { Path = file };
            var p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileInfo)));
            try
            {
                Marshal.StructureToPtr(info, p, false);
                return WinVerifyTrust(new IntPtr(-1), new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"), new Data { File = p }) == 0;
            }
            finally
            {
                Marshal.DestroyStructure(p, typeof(FileInfo));
                Marshal.FreeHGlobal(p);
            }
        }
    }
}
