using System.Runtime.InteropServices;
using System.Text;

namespace Dictum.Mac.Interop;

/// <summary>
/// Extended Audio File Services (AudioToolbox.framework): opens an audio file of any type the system can read, and converts
/// its data to a client PCM format on the way out. Plain C, no Objective-C. Every constant, struct layout and signature here
/// was read from the macOS SDK headers in Xcode on 09/12/2026 (paths relative to MacOSX.sdk/System/Library/Frameworks/):
/// AudioToolbox.framework/Headers/ExtendedAudioFile.h and AudioFile.h, CoreAudioTypes.framework/Headers/CoreAudioBaseTypes.h,
/// CoreFoundation.framework/Headers/CFURL.h. OSStatus is a 32-bit int; 0 is success. The stream format struct is
/// <see cref="CoreAudio.StreamDescription"/> (AudioStreamBasicDescription).
/// </summary>
internal static unsafe class ExtAudioFile
{
    private const string AudioToolbox = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";

    // ExtendedAudioFile.h:174-185 (ExtAudioFilePropertyID, a UInt32: ExtendedAudioFile.h:46)
    public static readonly uint PropertyFileDataFormat = CoreAudio.FourCC("ffmt");   // kExtAudioFileProperty_FileDataFormat (ASBD)
    public static readonly uint PropertyClientDataFormat = CoreAudio.FourCC("cfmt"); // kExtAudioFileProperty_ClientDataFormat (ASBD)
    public static readonly uint PropertyFileLengthFrames = CoreAudio.FourCC("#frm"); // kExtAudioFileProperty_FileLengthFrames (SInt64)

    /// <summary>AudioBuffer (CoreAudioBaseTypes.h:163): UInt32 mNumberChannels, UInt32 mDataByteSize, void* mData; 16 bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AudioBuffer
    {
        public uint NumberChannels;
        public uint DataByteSize;
        public void* Data;
    }

    /// <summary>
    /// AudioBufferList with one buffer (CoreAudioBaseTypes.h:179): UInt32 mNumberBuffers, then mBuffers[1]; the buffer is
    /// pointer-aligned, so it starts at offset 8 and the struct is 24 bytes. One interleaved buffer is all this reader uses.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AudioBufferList
    {
        public uint NumberBuffers;
        public AudioBuffer Buffer;
    }

    /// <summary>ExtAudioFileOpenURL (ExtendedAudioFile.h:252): opens for reading; the caller disposes the ExtAudioFileRef.</summary>
    [DllImport(AudioToolbox, EntryPoint = "ExtAudioFileOpenURL")]
    public static extern int OpenURL(nint url, out nint file);

    /// <summary>ExtAudioFileDispose (ExtendedAudioFile.h:388): closes the file and releases the reference.</summary>
    [DllImport(AudioToolbox, EntryPoint = "ExtAudioFileDispose")]
    public static extern int Dispose(nint file);

    /// <summary>
    /// ExtAudioFileRead (ExtendedAudioFile.h:425): reads up to <paramref name="frames"/> frames, converted to the client format,
    /// sequentially from the current position; <paramref name="frames"/> comes back as the count read, 0 at end of file.
    /// </summary>
    [DllImport(AudioToolbox, EntryPoint = "ExtAudioFileRead")]
    public static extern int Read(nint file, ref uint frames, AudioBufferList* data);

    /// <summary>ExtAudioFileGetProperty (ExtendedAudioFile.h:574).</summary>
    [DllImport(AudioToolbox, EntryPoint = "ExtAudioFileGetProperty")]
    public static extern int GetProperty(nint file, uint propertyId, ref uint dataSize, void* data);

    /// <summary>ExtAudioFileSetProperty (ExtendedAudioFile.h:595).</summary>
    [DllImport(AudioToolbox, EntryPoint = "ExtAudioFileSetProperty")]
    public static extern int SetProperty(nint file, uint propertyId, uint dataSize, void* data);

    /// <summary>
    /// CFURLCreateFromFileSystemRepresentation (CFURL.h:96): a file URL from the path's UTF-8 bytes, so spaces and non-ASCII
    /// characters need no escaping. The caller releases the CFURL (<see cref="CF.Release"/>); 0 when it cannot be made.
    /// </summary>
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", EntryPoint = "CFURLCreateFromFileSystemRepresentation")]
    private static extern nint CreateUrl(nint allocator, byte* buffer, nint length, [MarshalAs(UnmanagedType.I1)] bool isDirectory);

    public static nint FileUrl(string path)
    {
        var bytes = Encoding.UTF8.GetBytes(path);
        fixed (byte* p = bytes) return CreateUrl(0, p, bytes.Length, false);
    }
}
