#if WINDOWS
using System;
namespace ByteBar.Services
{
    /// <summary>Membuka file lewat aplikasi Store (UWP/MSIX) berdasarkan ID aplikasinya.</summary>
    internal static class StoreActivation
    {
        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        private class ApplicationActivationManager { }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),
         System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            int ActivateApplication([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string appUserModelId,
                [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string? arguments, int options, out uint processId);
            int ActivateForFile([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string appUserModelId,
                IntPtr itemArray, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string? verb, out uint processId);
            int ActivateForProtocol([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string appUserModelId,
                IntPtr itemArray, out uint processId);
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IntPtr item);
        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        private static extern int SHCreateShellItemArrayFromShellItem(IntPtr item, ref Guid riid, out IntPtr array);

        public static void ActivateForFile(string aumid, string file)
        {
            IntPtr item = IntPtr.Zero, arr = IntPtr.Zero;
            try
            {
                var iidItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
                var iidArr = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b");
                var mgr = (IApplicationActivationManager)new ApplicationActivationManager();
                if (SHCreateItemFromParsingName(file, IntPtr.Zero, ref iidItem, out item) == 0 &&
                    SHCreateShellItemArrayFromShellItem(item, ref iidArr, out arr) == 0 &&
                    mgr.ActivateForFile(aumid, arr, "open", out _) == 0) return;
                // Aplikasinya tidak mau menerima file ini: cukup buka aplikasinya.
                mgr.ActivateApplication(aumid, null, 0, out _);
            }
            catch (Exception ex) { CrashLog.Write("Membuka file di aplikasi Store", ex); }
            finally
            {
                if (arr != IntPtr.Zero) System.Runtime.InteropServices.Marshal.Release(arr);
                if (item != IntPtr.Zero) System.Runtime.InteropServices.Marshal.Release(item);
            }
        }
    }
}
#endif
