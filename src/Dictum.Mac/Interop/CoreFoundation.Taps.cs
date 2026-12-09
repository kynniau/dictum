using System.Runtime.InteropServices;

namespace Dictum.Mac.Interop;

/// <summary>
/// The Core Foundation calls the process-tap capture needs to describe its aggregate device (a CFDictionary holding CFString,
/// CFNumber and CFArray values). Signatures read from the macOS SDK on 09/12/2026 (MacOSX.sdk/System/Library/Frameworks/
/// CoreFoundation.framework/Headers/): CFNumberCreate CFNumber.h:74 (kCFNumberSInt32Type = 3, CFNumber.h:35), CFArrayCreate
/// CFArray.h:174 with kCFTypeArrayCallBacks CFArray.h:92, CFDictionaryCreate CFDictionary.h:284. Every Create result is the
/// caller's to <see cref="Release"/>; the collections retain what they hold, so the caller releases its own references too.
/// </summary>
internal static partial class CF
{
    [DllImport(Lib, EntryPoint = "CFNumberCreate")]
    private static extern nint NumberCreate(nint allocator, int type, in int value);

    [DllImport(Lib, EntryPoint = "CFArrayCreate")]
    private static extern nint ArrayCreate(nint allocator, nint[] values, nint count, nint callBacks);

    [DllImport(Lib, EntryPoint = "CFDictionaryCreate")]
    private static extern nint DictionaryCreateN(nint allocator, nint[] keys, nint[] values, nint count, nint keyCallBacks, nint valueCallBacks);

    /// <summary>A new CFNumber holding a 32-bit integer (the caller releases it).</summary>
    public static nint NumberInt32(int value) => NumberCreate(0, NumberSInt32, value);

    /// <summary>A new CFArray of CF objects, retained with kCFTypeArrayCallBacks (the caller releases it).</summary>
    public static nint ArrayOf(params nint[] values)
    {
        var lib = NativeLibrary.Load(Lib);
        return ArrayCreate(0, values, values.Length, NativeLibrary.GetExport(lib, "kCFTypeArrayCallBacks"));
    }

    /// <summary>A new CFDictionary of CF keys and values, retained with the CFType callbacks (the caller releases it).</summary>
    public static nint DictionaryOf(params (nint Key, nint Value)[] entries)
    {
        var lib = NativeLibrary.Load(Lib);
        return DictionaryCreateN(0, [.. entries.Select(e => e.Key)], [.. entries.Select(e => e.Value)], entries.Length,
            NativeLibrary.GetExport(lib, "kCFTypeDictionaryKeyCallBacks"), NativeLibrary.GetExport(lib, "kCFTypeDictionaryValueCallBacks"));
    }
}
