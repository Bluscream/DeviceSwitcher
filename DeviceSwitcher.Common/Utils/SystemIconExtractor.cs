using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace DeviceSwitcher.Common.Utils;

/// <summary>
/// Utility class for extracting system icons from Windows DLLs
/// </summary>
public static class SystemIconExtractor
{
    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr ExtractIcon(IntPtr hInst, string lpszExeFileName, int nIconIndex);

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern int ExtractIconEx(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll")]
    private static extern int SHGetStockIconInfo(uint siid, uint uFlags, ref SHSTOCKICONINFO psii);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHSTOCKICONINFO
    {
        public uint cbSize;
        public IntPtr hIcon;
        public int iSysImageIndex;
        public int iIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szPath;
    }

    private const uint SHGSI_ICON = 0x000000100;
    private const uint SHGSI_LARGEICON = 0x000000000;
    private const uint SHGSI_SMALLICON = 0x000000001;

    // Stock icon IDs from shell32.dll
    private const uint SIID_INPUT = 0x0000000E; // Input device icon
    private const uint SIID_APPLICATION = 0x00000003; // Generic application icon

    /// <summary>
    /// Gets the mouse icon from Windows system DLLs
    /// </summary>
    public static Icon? GetMouseIcon()
    {
        try
        {
            // Try main.cpl,0 - primary mouse icon
            var icon = ExtractIconFromDll("main.cpl", 0);
            if (icon != null)
                return icon;

            // Try setupapi.dll,1 - mouse icon
            icon = ExtractIconFromDll("setupapi.dll", 1);
            if (icon != null)
                return icon;

            // Fallback: try to get input device stock icon
            return GetStockIcon(SIID_INPUT);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the controller/gamepad icon from Windows system DLLs
    /// </summary>
    public static Icon? GetControllerIcon()
    {
        try
        {
            // Try setupapi.dll,36 - controller icon
            var icon = ExtractIconFromDll("setupapi.dll", 36);
            if (icon != null)
                return icon;

            // Try setupapi.dll,55 - controller icon
            icon = ExtractIconFromDll("setupapi.dll", 55);
            if (icon != null)
                return icon;

            // Try joy.cpl,0 - joystick/game controller icon
            icon = ExtractIconFromDll("joy.cpl", 0);
            if (icon != null)
                return icon;

            // Fallback: use input device icon
            return GetStockIcon(SIID_INPUT);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the keyboard icon from Windows system DLLs
    /// </summary>
    public static Icon? GetKeyboardIcon()
    {
        try
        {
            // Try main.cpl,5 - keyboard icon
            var icon = ExtractIconFromDll("main.cpl", 5);
            if (icon != null)
                return icon;

            // Fallback: use input device icon
            return GetStockIcon(SIID_INPUT);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Extracts an icon from a DLL file
    /// </summary>
    private static Icon? ExtractIconFromDll(string dllPath, int iconIndex)
    {
        try
        {
            // Get the system directory path
            string systemPath = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string fullPath = Path.Combine(systemPath, dllPath);

            if (!File.Exists(fullPath))
            {
                // Try Windows directory
                string windowsPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                fullPath = Path.Combine(windowsPath, "System32", dllPath);
                
                if (!File.Exists(fullPath))
                {
                    // Try SysWOW64 for 32-bit apps on 64-bit systems
                    fullPath = Path.Combine(windowsPath, "SysWOW64", dllPath);
                    if (!File.Exists(fullPath))
                        return null;
                }
            }

            // Extract large icon
            IntPtr hIconLarge = IntPtr.Zero;
            IntPtr hIconSmall = IntPtr.Zero;
            int result = ExtractIconEx(fullPath, iconIndex, out hIconLarge, out hIconSmall, 1);

            if (result > 0 && hIconLarge != IntPtr.Zero)
            {
                try
                {
                    Icon icon = (Icon)Icon.FromHandle(hIconLarge).Clone();
                    return icon;
                }
                finally
                {
                    // Clean up handles
                    if (hIconLarge != IntPtr.Zero)
                        DestroyIcon(hIconLarge);
                    if (hIconSmall != IntPtr.Zero)
                        DestroyIcon(hIconSmall);
                }
            }
        }
        catch
        {
            // Ignore errors
        }

        return null;
    }

    /// <summary>
    /// Gets a stock icon from Windows
    /// </summary>
    private static Icon? GetStockIcon(uint iconId)
    {
        try
        {
            SHSTOCKICONINFO sii = new SHSTOCKICONINFO();
            sii.cbSize = (uint)Marshal.SizeOf(typeof(SHSTOCKICONINFO));

            int result = SHGetStockIconInfo(iconId, SHGSI_ICON | SHGSI_LARGEICON, ref sii);
            if (result == 0 && sii.hIcon != IntPtr.Zero)
            {
                try
                {
                    Icon icon = (Icon)Icon.FromHandle(sii.hIcon).Clone();
                    return icon;
                }
                finally
                {
                    DestroyIcon(sii.hIcon);
                }
            }
        }
        catch
        {
            // Ignore errors
        }

        return null;
    }
}
