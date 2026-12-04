using System.Runtime.InteropServices;
using System.Text;

namespace BurningProgControl.Native;

/// <summary>ProgCtrl.dll（舊 StdMes.dll）。僅 checksum 流程會用到的子集；永不呼叫 StartProject。</summary>
internal static class ProgCtrlNative
{
    public const string DllFileName = "ProgCtrl.dll";

    [DllImport(DllFileName, EntryPoint = "AC_StartServiceSimple", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool StartServiceSimple();

    [DllImport(DllFileName, EntryPoint = "AC_StopService", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool StopService();

    [DllImport(DllFileName, EntryPoint = "AC_CheckService", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CheckService();

    [DllImport(DllFileName, EntryPoint = "AC_CreateProject", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CreateProject(string projectFile, string chipInfo, string dataFile, int quantity, int funcMode);

    [DllImport(DllFileName, EntryPoint = "AC_LoadProject", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool LoadProject(string projectFile);

    [DllImport(DllFileName, EntryPoint = "AC_LoadProjectWithLot", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool LoadProjectWithLot(string projectFile);

    [DllImport(DllFileName, EntryPoint = "AC_GetResult", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetResult(StringBuilder buffer, int size);

    [DllImport(DllFileName, EntryPoint = "AC_GetChecksum", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetChecksum(byte[] buffer);

    [DllImport(DllFileName, EntryPoint = "AC_GetChecksumExt_Json", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetChecksumExtJson(StringBuilder buffer, int size);

    [DllImport(DllFileName, EntryPoint = "AC_GetProjectInfo_Json", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetProjectInfoJson(StringBuilder buffer, int size, out int sizeNeed);
}
