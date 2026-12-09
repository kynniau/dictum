using System.Runtime.InteropServices;

namespace Dictum.Mac.Interop;

/// <summary>
/// Core Audio process taps (system audio capture, macOS 14.2 and later): a CATapDescription (Objective-C), the tap made from
/// it, a private aggregate device that carries the tap as its input, and an IOProc on that device. Every constant, struct
/// layout and signature here was read from the macOS SDK in Xcode on 09/12/2026 (paths relative to
/// MacOSX.sdk/System/Library/Frameworks/): CoreAudio.framework/Headers/AudioHardwareTapping.h, CATapDescription.h,
/// AudioHardware.h, AudioHardwareBase.h; CoreAudioTypes.framework/Headers/CoreAudioBaseTypes.h; Foundation.framework/
/// Headers/NSArray.h and NSUUID.h. Header line numbers are cited at each declaration. OSStatus is a 32-bit int; 0 is success.
/// AudioHardwareTapping.h and CATapDescription.h are wrapped in <c>#ifdef __OBJC__</c>, but the two tap functions are plain
/// C (inside <c>extern "C"</c>, AudioHardwareTapping.h:25-28) whose first argument is an Objective-C object pointer.
/// </summary>
internal static unsafe class CoreAudioTaps
{
    private const string CoreAudioLib = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";

    // AudioHardware.h:2020-2022 (Tap Object Properties).
    public static readonly uint TapUID = CoreAudio.FourCC("tuid");          // kAudioTapPropertyUID (caller releases the CFString)
    public static readonly uint TapFormat = CoreAudio.FourCC("tfmt");       // kAudioTapPropertyFormat (AudioStreamBasicDescription)
    // AudioHardwareBase.h:746.
    public static readonly uint DeviceIsAlive = CoreAudio.FourCC("livn");   // kAudioDevicePropertyDeviceIsAlive (UInt32)
    // AudioHardware.h:634 (documented :589-595): kAudioHardwarePropertyTranslatePIDToProcessObject on the system object; the
    // qualifier is a pid_t, the data an AudioObjectID; a PID with no process object gives kAudioObjectUnknown (0), not an error.
    public static readonly uint TranslatePidToProcessObject = CoreAudio.FourCC("id2p");

    // Aggregate device description keys, AudioHardware.h (#define string literals).
    public const string AggregateUid = "uid";                 // kAudioAggregateDeviceUIDKey, AudioHardware.h:1561
    public const string AggregateName = "name";               // kAudioAggregateDeviceNameKey, AudioHardware.h:1569
    public const string AggregateIsPrivate = "private";       // kAudioAggregateDeviceIsPrivateKey, AudioHardware.h:1609
    public const string AggregateIsStacked = "stacked";       // kAudioAggregateDeviceIsStackedKey, AudioHardware.h:1618
    public const string AggregateTapList = "taps";            // kAudioAggregateDeviceTapListKey, AudioHardware.h:1627
    public const string AggregateTapAutoStart = "tapautostart"; // kAudioAggregateDeviceTapAutoStartKey, AudioHardware.h:1640
    public const string SubTapUid = "uid";                    // kAudioSubTapUIDKey, AudioHardware.h:1861
    public const string SubTapDriftCompensation = "drift";    // kAudioSubTapDriftCompensationKey, AudioHardware.h:1887

    /// <summary>CATapUnmuted (CATapDescription.h:31): the tapped audio still plays.</summary>
    public const nint TapUnmuted = 0;

    /// <summary>AudioBuffer (CoreAudioBaseTypes.h:163-168): mNumberChannels, mDataByteSize, mData. 16 bytes on 64-bit.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AudioBuffer
    {
        public uint NumberChannels;
        public uint DataByteSize;
        public nint Data;
    }

    /// <summary>
    /// AudioBufferList (CoreAudioBaseTypes.h:179-183): mNumberBuffers, then a variable-length array of AudioBuffer. The array
    /// is pointer-aligned, so on 64-bit the first AudioBuffer starts at offset 8. Only the first is read here.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AudioBufferList
    {
        public uint NumberBuffers;
        public AudioBuffer First;
    }

    /// <summary>AudioHardwareCreateProcessTap (AudioHardwareTapping.h:42-44), API_AVAILABLE(macos(14.2)).</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioHardwareCreateProcessTap")]
    public static extern int CreateProcessTap(nint description, out uint tapId);

    /// <summary>AudioHardwareDestroyProcessTap (AudioHardwareTapping.h:53-54), API_AVAILABLE(macos(14.2)).</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioHardwareDestroyProcessTap")]
    public static extern int DestroyProcessTap(uint tapId);

    /// <summary>AudioHardwareCreateAggregateDevice (AudioHardware.h:667-668), macOS 10.9.</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioHardwareCreateAggregateDevice")]
    public static extern int CreateAggregateDevice(nint description, out uint deviceId);

    /// <summary>AudioHardwareDestroyAggregateDevice (AudioHardware.h:680), macOS 10.9; the header says destruction is asynchronous.</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioHardwareDestroyAggregateDevice")]
    public static extern int DestroyAggregateDevice(uint deviceId);

    /// <param name="ioProc">An AudioDeviceIOProc (AudioHardware.h:787-793): <c>OSStatus (AudioObjectID, const AudioTimeStamp*,
    /// const AudioBufferList* inInputData, const AudioTimeStamp* inInputTime, AudioBufferList*, const AudioTimeStamp*, void*)</c>,
    /// marked CA_REALTIME_API.</param>
    /// <remarks>AudioDeviceCreateIOProcID (AudioHardware.h:1372-1375), macOS 10.5.</remarks>
    [DllImport(CoreAudioLib, EntryPoint = "AudioDeviceCreateIOProcID")]
    public static extern int CreateIOProcID(uint deviceId, nint ioProc, nint clientData, out nint procId);

    /// <summary>AudioDeviceDestroyIOProcID (AudioHardware.h:1413-1414), macOS 10.5.</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioDeviceDestroyIOProcID")]
    public static extern int DestroyIOProcID(uint deviceId, nint procId);

    /// <summary>AudioDeviceStart (AudioHardware.h:1430-1431).</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioDeviceStart")]
    public static extern int DeviceStart(uint deviceId, nint procId);

    /// <summary>AudioDeviceStop (AudioHardware.h:1468-1469).</summary>
    [DllImport(CoreAudioLib, EntryPoint = "AudioDeviceStop")]
    public static extern int DeviceStop(uint deviceId, nint procId);

    /// <summary>
    /// A new CATapDescription (the caller releases it): <c>initStereoGlobalTapButExcludeProcesses:</c> (CATapDescription.h:66:
    /// every process that outputs audio, mixed to stereo, except those given) with <paramref name="excludedProcesses"/>, then
    /// <c>setName:</c> (property CATapDescription.h:117), <c>setUUID:</c> (:123), <c>setPrivate:</c> (the <c>privateTap</c>
    /// setter, :160) and <c>setMuteBehavior:</c> CATapUnmuted (:173). The array is "An NSArray of NSNumbers where each NSNumber
    /// holds an AudioObjectID of the process object to exclude from the tap" (CATapDescription.h:63): an NSMutableArray
    /// (<c>+array</c>, NSArray.h:713; <c>addObject:</c>, :1057) of <c>+[NSNumber numberWithUnsignedInt:]</c> (NSValue.h:290;
    /// AudioObjectID is UInt32, AudioHardwareBase.h:47). The array, the numbers and <c>+[NSUUID UUID]</c> (NSUUID.h:32) are
    /// autoreleased: call inside an <see cref="ObjC.AutoreleasePool"/>. Throws when the class is missing.
    /// </summary>
    public static nint NewGlobalTapDescription(string name, IReadOnlyList<uint> excludedProcesses)
    {
        // CATapDescription lives in CoreAudio.framework (CATapDescription.h:44, API_AVAILABLE(macos(12.0))); load it so the
        // class resolves even before any other Core Audio call.
        NativeLibrary.Load(CoreAudioLib);
        var excluded = ObjC.Send(ObjC.Class("NSMutableArray"), ObjC.Sel("array"));
        foreach (var process in excludedProcesses)
            ObjC.SendVoid(excluded, ObjC.Sel("addObject:"), ObjC.Send(ObjC.Class("NSNumber"), ObjC.Sel("numberWithUnsignedInt:"), (nint)process));
        var description = ObjC.Send(ObjC.Send(ObjC.Class("CATapDescription"), ObjC.Sel("alloc")),
            ObjC.Sel("initStereoGlobalTapButExcludeProcesses:"), excluded);
        if (description == 0) throw new InvalidOperationException("CATapDescription initStereoGlobalTapButExcludeProcesses: returned nil.");
        ObjC.SendVoid(description, ObjC.Sel("setName:"), ObjC.NSString(name));
        ObjC.SendVoid(description, ObjC.Sel("setUUID:"), ObjC.Send(ObjC.Class("NSUUID"), ObjC.Sel("UUID")));
        ObjC.SendVoid(description, ObjC.Sel("setPrivate:"), true);
        ObjC.SendVoid(description, ObjC.Sel("setMuteBehavior:"), TapUnmuted);
        return description;
    }
}
