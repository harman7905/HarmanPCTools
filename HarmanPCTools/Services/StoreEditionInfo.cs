using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace HarmanPCTools.Services;

internal static class StoreEditionInfo
{
#if STORE_PACKAGE
    internal static bool IsStoreBuild => true;
#else
    internal static bool IsStoreBuild => false;
#endif

    internal static string DisplayName => IsStoreBuild
        ? "PC Toolkit — Designed by Harman"
        : "Harman PC Toolkit";

    internal static string DataDirectory
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!IsStoreBuild) return Path.Combine(local, "HarmanPCTools");

            // Package LocalState is writable, version-independent, and managed by Windows.
            // The unregistered Store build used by development tests has its own isolated folder.
            uint length = 0;
            const int insufficientBuffer = 122;
            if (GetCurrentPackageFamilyName(ref length, null) == insufficientBuffer && length > 0 && length <= 256)
            {
                var family = new StringBuilder((int)length);
                if (GetCurrentPackageFamilyName(ref length, family) == 0)
                    return Path.Combine(local, "Packages", family.ToString(), "LocalState");
            }
            return Path.Combine(local, "HarmanPCTools.StorePreview");
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder? packageFamilyName);
}
