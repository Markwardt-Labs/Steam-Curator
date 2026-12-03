namespace Markwardt.SteamCurator;

/// <summary>The functions of the system's GStreamer that playing video needs.</summary>
internal static class GStreamer
{
    /// <summary>The format of positions given in nanoseconds.</summary>
    public static readonly int TimeFormat = 3;

    /// <summary>Seeks at once, to the nearest place that can be decoded from.</summary>
    public static readonly int FlushToKeyFrame = 1 | 4;

    /// <summary>The messages of the end of the stream, of errors and of buffering.</summary>
    public static readonly int WatchedMessages = 1 | 2 | 32;

    /// <summary>Maps a buffer for reading.</summary>
    public static readonly int ReadAccess = 1;

    // Attributes need constants. The names are those the resolver below answers to.
    private const string Core = "gstreamer";
    private const string App = "gstapp";
    private const string Objects = "gobject";
    private const string Utility = "glib";

    static GStreamer()
        => NativeLibrary.SetDllImportResolver(typeof(GStreamer).Assembly, Resolve);

    /// <summary>What a pipeline is doing.</summary>
    public enum State
    {
        /// <summary>Holding nothing.</summary>
        Null = 1,

        /// <summary>Ready to continue.</summary>
        Paused = 3,

        /// <summary>Playing.</summary>
        Playing = 4
    }

    [DllImport(Core, EntryPoint = "gst_segtrap_set_enabled")]
    public static extern void SetSegmentationTrap([MarshalAs(UnmanagedType.Bool)] bool enabled);

    [DllImport(Core, EntryPoint = "gst_init_check")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InitCheck(IntPtr argumentCount, IntPtr arguments, out IntPtr error);

    [DllImport(Core, EntryPoint = "gst_version")]
    public static extern void GetVersion(out uint major, out uint minor, out uint micro, out uint nano);

    [DllImport(Core, EntryPoint = "gst_element_factory_make")]
    public static extern IntPtr MakeElement([MarshalAs(UnmanagedType.LPUTF8Str)] string factory, [MarshalAs(UnmanagedType.LPUTF8Str)] string? name);

    [DllImport(Core, EntryPoint = "gst_parse_bin_from_description")]
    public static extern IntPtr ParseBin([MarshalAs(UnmanagedType.LPUTF8Str)] string description, [MarshalAs(UnmanagedType.Bool)] bool linkEnds, out IntPtr error);

    [DllImport(Core, EntryPoint = "gst_bin_get_by_name")]
    public static extern IntPtr GetByName(IntPtr bin, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(Core, EntryPoint = "gst_util_set_object_arg")]
    public static extern void SetArgument(IntPtr target, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(Core, EntryPoint = "gst_element_set_state")]
    public static extern int SetState(IntPtr element, State state);

    [DllImport(Core, EntryPoint = "gst_element_get_bus")]
    public static extern IntPtr GetBus(IntPtr element);

    [DllImport(Core, EntryPoint = "gst_bus_pop_filtered")]
    public static extern IntPtr PopMessage(IntPtr bus, int types);

    [DllImport(Core, EntryPoint = "gst_message_get_structure")]
    public static extern IntPtr GetStructure(IntPtr message);

    [DllImport(Core, EntryPoint = "gst_structure_get_name")]
    public static extern IntPtr GetStructureName(IntPtr structure);

    [DllImport(Core, EntryPoint = "gst_message_parse_error")]
    public static extern void ParseError(IntPtr message, out IntPtr error, out IntPtr debug);

    [DllImport(Core, EntryPoint = "gst_message_parse_buffering")]
    public static extern void ParseBuffering(IntPtr message, out int percent);

    [DllImport(Core, EntryPoint = "gst_mini_object_unref")]
    public static extern void UnrefMiniObject(IntPtr target);

    [DllImport(Core, EntryPoint = "gst_object_unref")]
    public static extern void Unref(IntPtr target);

    [DllImport(Core, EntryPoint = "gst_element_query_position")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryPosition(IntPtr element, int format, out long position);

    [DllImport(Core, EntryPoint = "gst_element_query_duration")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryDuration(IntPtr element, int format, out long duration);

    [DllImport(Core, EntryPoint = "gst_element_seek_simple")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Seek(IntPtr element, int format, int flags, long position);

    [DllImport(Core, EntryPoint = "gst_sample_get_buffer")]
    public static extern IntPtr GetBuffer(IntPtr sample);

    [DllImport(Core, EntryPoint = "gst_sample_get_caps")]
    public static extern IntPtr GetCaps(IntPtr sample);

    [DllImport(Core, EntryPoint = "gst_caps_get_structure")]
    public static extern IntPtr GetCapsStructure(IntPtr caps, uint index);

    [DllImport(Core, EntryPoint = "gst_structure_get_int")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetNumber(IntPtr structure, [MarshalAs(UnmanagedType.LPUTF8Str)] string field, out int value);

    [DllImport(Core, EntryPoint = "gst_buffer_map")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Map(IntPtr buffer, out MapInfo map, int flags);

    [DllImport(Core, EntryPoint = "gst_buffer_unmap")]
    public static extern void Unmap(IntPtr buffer, ref MapInfo map);

    [DllImport(App, EntryPoint = "gst_app_sink_try_pull_sample")]
    public static extern IntPtr PullSample(IntPtr sink, ulong timeout);

    [DllImport(App, EntryPoint = "gst_app_sink_try_pull_preroll")]
    public static extern IntPtr PullPreroll(IntPtr sink, ulong timeout);

    [DllImport(Utility, EntryPoint = "g_free")]
    public static extern void Free(IntPtr memory);

    /// <summary>Sets a property whose value is an element.</summary>
    /// <param name="target">The object with the property.</param>
    /// <param name="name">The property's name.</param>
    /// <param name="element">The element.</param>
    public static void SetObject(IntPtr target, string name, IntPtr element)
    {
        Value value = default;
        InitValue(ref value, GetElementType());
        SetValueObject(ref value, element);
        SetProperty(target, name, ref value);
        UnsetValue(ref value);
    }

    /// <summary>Reads the message of an error and frees it.</summary>
    /// <param name="error">The error, which may be null.</param>
    /// <returns>The message, or empty for a null error.</returns>
    public static string TakeError(IntPtr error)
    {
        if (error == IntPtr.Zero)
        {
            return string.Empty;
        }

        // The message follows two numbers of four bytes each.
        string message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error, 8)) ?? string.Empty;
        FreeError(error);
        return message;
    }

    [DllImport(Core, EntryPoint = "gst_element_get_type")]
    private static extern IntPtr GetElementType();

    [DllImport(Objects, EntryPoint = "g_value_init")]
    private static extern void InitValue(ref Value value, IntPtr type);

    [DllImport(Objects, EntryPoint = "g_value_set_object")]
    private static extern void SetValueObject(ref Value value, IntPtr target);

    [DllImport(Objects, EntryPoint = "g_object_set_property")]
    private static extern void SetProperty(IntPtr target, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, ref Value value);

    [DllImport(Objects, EntryPoint = "g_value_unset")]
    private static extern void UnsetValue(ref Value value);

    [DllImport(Utility, EntryPoint = "g_error_free")]
    private static extern void FreeError(IntPtr error);

    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? path)
    {
        string? file = name switch
        {
            Core => OperatingSystem.IsWindows() ? "gstreamer-1.0-0.dll" : "libgstreamer-1.0.so.0",
            App => OperatingSystem.IsWindows() ? "gstapp-1.0-0.dll" : "libgstapp-1.0.so.0",
            Objects => OperatingSystem.IsWindows() ? "gobject-2.0-0.dll" : "libgobject-2.0.so.0",
            Utility => OperatingSystem.IsWindows() ? "glib-2.0-0.dll" : "libglib-2.0.so.0",
            _ => null
        };
        if (file is null)
        {
            return IntPtr.Zero;
        }

        return NativeLibrary.Load(OperatingSystem.IsWindows() && FindWindowsFolder() is string folder ? Path.Combine(folder, file) : file);
    }

    // The Windows installer names its folder in a variable but does not put it on the path.
    private static string? FindWindowsFolder()
    {
        string? folder = new[]
        {
            Environment.GetEnvironmentVariable("GSTREAMER_1_0_ROOT_MSVC_X86_64"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "gstreamer", "1.0", "msvc_x86_64"),
            @"C:\gstreamer\1.0\msvc_x86_64"
        }
            .Where(x => !string.IsNullOrEmpty(x))
            .Select(x => Path.Combine(x!, "bin"))
            .FirstOrDefault(Directory.Exists);
        string search = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

        // Plugins find the libraries they need through the path.
        if (folder is not null && !search.Contains(folder, StringComparison.OrdinalIgnoreCase))
        {
            Environment.SetEnvironmentVariable("PATH", $"{folder};{search}");
        }

        return folder;
    }

    /// <summary>The place of a mapped buffer's bytes, laid out as GStreamer does.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MapInfo
    {
        /// <summary>The mapped memory.</summary>
        public IntPtr Memory;

        /// <summary>The access the mapping gives.</summary>
        public int Flags;

        /// <summary>The first byte.</summary>
        public IntPtr Data;

        /// <summary>The number of bytes.</summary>
        public nuint Size;

        /// <summary>The number of bytes there is room for.</summary>
        public nuint MaxSize;

        private readonly IntPtr user0;
        private readonly IntPtr user1;
        private readonly IntPtr user2;
        private readonly IntPtr user3;
        private readonly IntPtr reserved0;
        private readonly IntPtr reserved1;
        private readonly IntPtr reserved2;
        private readonly IntPtr reserved3;
    }

    // GLib's box for a value of any type.
    [StructLayout(LayoutKind.Sequential)]
    private struct Value
    {
        private readonly IntPtr type;
        private readonly long first;
        private readonly long second;
    }
}
