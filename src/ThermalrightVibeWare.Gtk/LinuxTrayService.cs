/* VBWR B
 *
 * Project: Thermalright VibeWare
 * Repository: https://github.com/umbertotechnopreneur/thermalright
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * File: LinuxTrayService.cs
 * Purpose: Exports the studio tray icon and actions to a desktop StatusNotifier host.
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Modified with AI: OpenAI Codex; GTK 4 desktop integration; 2026-12-02.
 * Human guidance: Umberto Giacobbi; native Linux migration and tray behavior.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * SPDX-License-Identifier: MIT
 *
 * VBWR E */

using System.Globalization;
using System.Runtime.InteropServices;

namespace ThermalrightVibeWare.GtkDesktop;

/// <summary>Owns one session-bus StatusNotifierItem and its static dbusmenu on the GTK main context.</summary>
internal sealed class LinuxTrayService : IDisposable
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private const string WatcherPath = "/StatusNotifierWatcher";
    private const string Item = "org.kde.StatusNotifierItem";
    private const string ItemPath = "/StatusNotifierItem";
    private const string Menu = "com.canonical.dbusmenu";
    private const string MenuPath = "/MenuBar";
    private const string Properties = "org.freedesktop.DBus.Properties";
    private const string Bus = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";

    private const string Introspection = """
        <node>
          <interface name="org.kde.StatusNotifierItem">
            <method name="Activate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
            <method name="SecondaryActivate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
            <method name="ContextMenu"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
            <method name="Scroll"><arg type="i" direction="in"/><arg type="s" direction="in"/></method>
            <property name="Category" type="s" access="read"/>
            <property name="Id" type="s" access="read"/>
            <property name="Title" type="s" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="WindowId" type="i" access="read"/>
            <property name="IconName" type="s" access="read"/>
            <property name="IconPixmap" type="a(iiay)" access="read"/>
            <property name="IconThemePath" type="s" access="read"/>
            <property name="Menu" type="o" access="read"/>
            <property name="ItemIsMenu" type="b" access="read"/>
            <property name="ToolTip" type="(sa(iiay)ss)" access="read"/>
          </interface>
          <interface name="com.canonical.dbusmenu">
            <method name="GetLayout"><arg type="i" direction="in"/><arg type="i" direction="in"/><arg type="as" direction="in"/><arg type="u" direction="out"/><arg type="(ia{sv}av)" direction="out"/></method>
            <method name="GetGroupProperties"><arg type="ai" direction="in"/><arg type="as" direction="in"/><arg type="a(ia{sv})" direction="out"/></method>
            <method name="GetProperty"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
            <method name="Event"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="in"/><arg type="u" direction="in"/></method>
            <method name="EventGroup"><arg type="a(isvu)" direction="in"/><arg type="ai" direction="out"/></method>
            <method name="AboutToShow"><arg type="i" direction="in"/><arg type="b" direction="out"/></method>
            <method name="AboutToShowGroup"><arg type="ai" direction="in"/><arg type="ai" direction="out"/><arg type="ai" direction="out"/></method>
            <property name="Version" type="u" access="read"/>
            <property name="TextDirection" type="s" access="read"/>
            <property name="Status" type="s" access="read"/>
            <property name="IconThemePath" type="as" access="read"/>
          </interface>
        </node>
        """;

    private static readonly string IconThemePath = Path.Combine(AppContext.BaseDirectory, "Assets");
    private readonly Gio.DBusConnection _connection;
    private readonly Action<bool> _availabilityChanged;
    private readonly (string Label, Action Action)[] _actions;
    private readonly Native.MethodCall _onMethod;
    private readonly Native.GetProperty _onProperty;
    private nint _vtable;
    private uint _itemId;
    private uint _menuId;
    private uint _watcherSubscription;
    private uint _hostSubscription;
    private int _watcherGeneration;
    private bool _registered;
    private bool _disposed;

    /// <summary>Reports whether a desktop host can display the icon and restore a hidden window.</summary>
    public bool Available { get; private set; }

    /// <summary>Opens a tray on the application bus when possible and leaves the window usable otherwise.</summary>
    public static LinuxTrayService? TryCreate(Gio.DBusConnection? connection, Action show, Action quit, Action about,
        Action<bool> availabilityChanged)
    {
        if (connection is null)
        {
            Console.Error.WriteLine($"{Program.Title} tray: No desktop session bus is available.");
            return null;
        }

        var tray = new LinuxTrayService(connection, show, quit, about, availabilityChanged);
        try
        {
            tray.Export();
            return tray;
        }
        catch (Exception error)
        {
            tray.Dispose();
            Console.Error.WriteLine($"{Program.Title} tray: {error.Message}");
            return null;
        }
    }

    /// <summary>Keeps the native callback delegates rooted for the full lifetime of both exports.</summary>
    private LinuxTrayService(Gio.DBusConnection connection, Action show, Action quit, Action about,
        Action<bool> availabilityChanged)
    {
        _connection = connection;
        _availabilityChanged = availabilityChanged;
        _actions = [("Open", show), ("About", about), ("Close app", quit)];
        _onMethod = OnMethod;
        _onProperty = OnProperty;
    }

    /// <summary>Exports the icon and menu before registering with the desktop. The host can query either immediately.</summary>
    private void Export()
    {
        using var node = Gio.DBusNodeInfo.NewForXml(Introspection);
        var table = new Native.InterfaceVTable(Marshal.GetFunctionPointerForDelegate(_onMethod),
            Marshal.GetFunctionPointerForDelegate(_onProperty));
        _vtable = Marshal.AllocHGlobal(Marshal.SizeOf<Native.InterfaceVTable>());
        Marshal.StructureToPtr(table, _vtable, false);
        _itemId = Register(Item, ItemPath);
        _menuId = Register(Menu, MenuPath);
        _watcherSubscription = _connection.SignalSubscribe(Bus, Bus, "NameOwnerChanged", BusPath, Watcher,
            Gio.DBusSignalFlags.None, (_, _, _, _, _, args) => WatcherChanged(args));
        _hostSubscription = _connection.SignalSubscribe(Watcher, Watcher, null, WatcherPath, null,
            Gio.DBusSignalFlags.None, (_, _, _, _, signal, _) =>
            {
                if (_registered && signal is "StatusNotifierHostRegistered" or "StatusNotifierHostUnregistered")
                { _ = RefreshHostAsync(_watcherGeneration); }
            });
        _ = RegisterWithWatcherAsync();

        uint Register(string name, string path)
        {
            using var info = node.LookupInterface(name) ?? throw new InvalidOperationException($"Missing D-Bus interface {name}.");
            var id = Native.RegisterObject(_connection.Handle.DangerousGetHandle(), path,
                info.Handle.DangerousGetHandle(), _vtable, 0, 0, out var error);
            if (id != 0) { return id; }
            if (error != 0) { Native.FreeError(error); }
            throw new InvalidOperationException($"Could not export D-Bus interface {name}.");
        }
    }

    /// <summary>Recovers registration after a desktop shell restart and reopens the window while disconnected.</summary>
    private void WatcherChanged(GLib.Variant args)
    {
        if (_disposed) { return; }
        using var nextOwner = args.GetChildValue(2);
        ++_watcherGeneration;
        _registered = false;
        SetAvailable(false);
        if (!string.IsNullOrEmpty(nextOwner.GetString(out _))) { _ = RegisterWithWatcherAsync(); }
    }

    /// <summary>Registers with the current desktop watcher without blocking GTK or activating another application.</summary>
    private async Task RegisterWithWatcherAsync()
    {
        var generation = ++_watcherGeneration;
        try
        {
            using var watcherName = Parse($"('{Watcher}',)");
            using var nameOwner = await _connection.CallAsync(Bus, BusPath, Bus, "NameHasOwner", watcherName);
            if (_disposed || generation != _watcherGeneration) { return; }
            using var owned = nameOwner.GetChildValue(0);
            if (!owned.GetBoolean())
            {
                Console.Error.WriteLine($"{Program.Title} tray: This desktop has no StatusNotifier watcher.");
                return;
            }

            var uniqueName = _connection.UniqueName ?? throw new InvalidOperationException("The tray has no session bus name.");
            using var item = Parse($"('{uniqueName}',)");
            using var registration = await _connection.CallAsync(Watcher, WatcherPath, Watcher, "RegisterStatusNotifierItem", item);
            if (_disposed || generation != _watcherGeneration) { return; }
            _registered = true;
            await RefreshHostAsync(generation);
        }
        catch (Exception error) when (error is GLib.GException or InvalidOperationException)
        {
            if (!_disposed && generation == _watcherGeneration)
            { Console.Error.WriteLine($"{Program.Title} tray: {error.Message}"); }
        }
    }

    /// <summary>Enables tray-only actions only when the watcher reports an actual display host.</summary>
    private async Task RefreshHostAsync(int generation)
    {
        try
        {
            using var property = Parse($"('{Watcher}', 'IsStatusNotifierHostRegistered')");
            using var reply = await _connection.CallAsync(Watcher, WatcherPath, Properties, "Get", property);
            if (_disposed || generation != _watcherGeneration) { return; }
            using var boxed = reply.GetChildValue(0);
            using var result = boxed.GetVariant();
            SetAvailable(result.GetBoolean());
            if (!Available) { Console.Error.WriteLine($"{Program.Title} tray: No StatusNotifier host is active."); }
        }
        catch (GLib.GException error)
        {
            if (_disposed || generation != _watcherGeneration) { return; }
            SetAvailable(false);
            Console.Error.WriteLine($"{Program.Title} tray: {error.Message}");
        }
    }

    /// <summary>Updates the UI when the desktop gains or loses the ability to show the tray.</summary>
    private void SetAvailable(bool available)
    {
        if (Available == available) { return; }
        Available = available;
        _availabilityChanged(available);
    }

    /// <summary>Supplies typed properties to the desktop without allowing failures through the native callback.</summary>
    private nint OnProperty(nint connection, nint sender, nint path, nint interfaceName, nint name, nint error, nint data)
    {
        try
        {
            var property = Marshal.PtrToStringUTF8(name);
            var value = Marshal.PtrToStringUTF8(interfaceName) == Item ? property switch
            {
                "Category" => "'ApplicationStatus'",
                "Id" => $"'{Program.IconName}'",
                "Title" => $"'{Program.Title}'",
                "Status" => "'Active'",
                "WindowId" => "int32 0",
                "IconName" => $"'{Program.IconName}'",
                "IconPixmap" => "@a(iiay) []",
                "IconThemePath" => Quote(IconThemePath),
                "Menu" => $"objectpath '{MenuPath}'",
                "ItemIsMenu" => "false",
                "ToolTip" => $"('{Program.IconName}', @a(iiay) [], '{Program.Title}', '')",
                _ => null
            } : property switch
            {
                "Version" => "uint32 3",
                "TextDirection" => "'ltr'",
                "Status" => "'normal'",
                "IconThemePath" => "@as []",
                _ => null
            };
            if (value is null) { return 0; }
            using var variant = Parse(value);
            return Native.RefVariant(variant.Handle.DangerousGetHandle());
        }
        catch (Exception failure)
        {
            Console.Error.WriteLine($"{Program.Title} tray: {failure.Message}");
            return 0;
        }
    }

    /// <summary>Answers protocol methods and posts visible actions after the reply is queued.</summary>
    private void OnMethod(nint connection, nint sender, nint path, nint interfaceName, nint methodName,
        nint arguments, nint invocation, nint data)
    {
        try
        {
            var method = Marshal.PtrToStringUTF8(methodName);
            if (Marshal.PtrToStringUTF8(interfaceName) == Item)
            {
                if (method is "Activate" or "SecondaryActivate") { Activate(1); }
                Native.ReturnValue(invocation, 0);
                return;
            }

            var answer = method switch
            {
                "GetLayout" => GetLayout(arguments),
                "GetGroupProperties" => GetGroupProperties(arguments),
                "GetProperty" => GetProperty(arguments),
                "Event" => ReceiveEvent(arguments),
                "EventGroup" => ReceiveEvents(arguments),
                "AboutToShow" => "(false,)",
                "AboutToShowGroup" => "(@ai [], @ai [])",
                _ => throw new ArgumentException("Unknown tray method.")
            };
            using var variant = answer is null ? null : Parse(answer);
            Native.ReturnValue(invocation, variant?.Handle.DangerousGetHandle() ?? 0);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{Program.Title} tray: {error.Message}");
            Native.ReturnError(invocation, "org.freedesktop.DBus.Error.InvalidArgs", "Invalid tray request.");
        }
    }

    /// <summary>Exposes the static menu tree and honors the requested recursion depth and property filter.</summary>
    private string GetLayout(nint arguments)
    {
        var parent = ReadInt(arguments, 0);
        var depth = ReadInt(arguments, 1);
        var requested = ReadProperties(arguments, 2);
        var children = parent == 0 && depth != 0
            ? string.Join(", ", Enumerable.Range(1, _actions.Length).Select(id => $"<{LayoutItem(id, requested)}>"))
            : "";
        return $"(uint32 1, {LayoutItem(parent, requested, children)})";
    }

    /// <summary>Answers an explicit group lookup, or reports every item for an empty ID list.</summary>
    private string GetGroupProperties(nint arguments)
    {
        using var ids = ReadChild(arguments, 0);
        var count = BoundedCount(ids.Handle);
        var requested = ReadProperties(arguments, 1);
        var selection = count == 0
            ? Enumerable.Range(0, _actions.Length + 1)
            : Enumerable.Range(0, count).Select(i => ReadInt(ids.Handle, i)).Where(id => id >= 0 && id <= _actions.Length);
        return $"(@a(ia{{sv}}) [{string.Join(", ", selection.Select(id => $"({Format(id)}, {MenuProperties(id, requested)})"))}],)";
    }

    /// <summary>Looks up one typed menu property for the desktop menu renderer.</summary>
    private string GetProperty(nint arguments)
    {
        var id = ReadInt(arguments, 0);
        var name = ReadString(arguments, 1);
        var value = MenuProperty(id, name) ?? throw new ArgumentException("Unknown menu property.");
        return $"(<{value}>,)";
    }

    /// <summary>Handles supported menu clicks and ignores unrelated lifecycle events.</summary>
    private string? ReceiveEvent(nint arguments)
    {
        if (ReadString(arguments, 1) == "clicked") { Activate(ReadInt(arguments, 0)); }
        return null;
    }

    /// <summary>Handles a batch of menu events and returns the IDs that were unavailable.</summary>
    private string ReceiveEvents(nint arguments)
    {
        using var events = ReadChild(arguments, 0);
        var errors = new List<int>();
        var count = BoundedCount(events.Handle);
        for (var index = 0; index < count; index++)
        {
            using var entry = ReadChild(events.Handle, index);
            var id = ReadInt(entry.Handle, 0);
            if (id < 0 || id > _actions.Length) { errors.Add(id); }
            else { ReceiveEvent(entry.Handle); }
        }
        return $"(@ai [{string.Join(", ", errors.Select(Format))}],)";
    }

    /// <summary>Defers actions so a Quit request can return its reply before the exports are removed.</summary>
    private void Activate(int id)
    {
        if (id < 1 || id > _actions.Length) { return; }
        GLib.Functions.IdleAdd(0, () =>
        {
            if (!_disposed) { _actions[id - 1].Action(); }
            return false;
        });
    }

    /// <summary>Serializes a menu node in the GLib variant text format used by GetLayout.</summary>
    private string LayoutItem(int id, string[] requested, string children = "") =>
        $"({Format(id)}, {MenuProperties(id, requested)}, @av [{children}])";

    /// <summary>Supplies the menu item properties supported by the static studio menu.</summary>
    private string MenuProperties(int id, string[] requested)
    {
        string[] supported = id == 0 ? ["children-display"] : ["label", "enabled", "visible"];
        var entries = supported.Where(name => requested.Length == 0 || requested.Contains(name))
            .Select(name => (Name: name, Value: MenuProperty(id, name)))
            .Where(entry => entry.Value is not null)
            .Select(entry => $"'{entry.Name}': <{entry.Value}>");
        return $"@a{{sv}} {{{string.Join(", ", entries)}}}";
    }

    /// <summary>Supplies a strongly typed property value for a known menu ID.</summary>
    private string? MenuProperty(int id, string name)
    {
        if (id == 0) { return name == "children-display" ? "'submenu'" : null; }
        if (id < 1 || id > _actions.Length) { return null; }
        return name switch
        {
            "label" => Quote(_actions[id - 1].Label),
            "enabled" or "visible" => "true",
            _ => null
        };
    }

    /// <summary>Parses an application-generated GLib variant expression.</summary>
    private static GLib.Variant Parse(string expression) => GLib.Variant.Parse(null, expression, null, null);

    /// <summary>Encodes a string value without relying on process locale or hand-written escapes.</summary>
    private static string Quote(string value)
    {
        using var variant = GLib.Variant.NewString(value);
        return variant.Print(false);
    }

    /// <summary>Formats a D-Bus menu identifier using GLib's locale-independent syntax.</summary>
    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Reads a bounded filter array from a menu method argument.</summary>
    private static string[] ReadProperties(nint arguments, int index)
    {
        using var parent = ReadChild(arguments, index);
        return Enumerable.Range(0, BoundedCount(parent.Handle)).Select(i => ReadString(parent.Handle, i)).ToArray();
    }

    /// <summary>Rejects oversized arrays from other processes on the desktop bus.</summary>
    private static int BoundedCount(nint pointer)
    {
        var count = Native.ChildCount(pointer);
        return count <= 128 ? (int)count : throw new ArgumentException("Too many tray arguments.");
    }

    /// <summary>Reads the typed menu ID at the given argument index.</summary>
    private static int ReadInt(nint parent, int index)
    {
        using var child = ReadChild(parent, index);
        return Native.ReadInt(child.Handle);
    }

    /// <summary>Reads the typed string at the given argument index.</summary>
    private static string ReadString(nint parent, int index)
    {
        using var child = ReadChild(parent, index);
        return Marshal.PtrToStringUTF8(Native.ReadString(child.Handle, 0)) ?? "";
    }

    /// <summary>Acquires a temporary reference to a typed child from an incoming D-Bus tuple or array.</summary>
    private static VariantReference ReadChild(nint parent, int index) => new(Native.ChildValue(parent, (nuint)index));

    /// <summary>Releases an acquired GVariant reference without taking ownership of incoming message arguments.</summary>
    private readonly record struct VariantReference(nint Handle) : IDisposable
    {
        /// <summary>Releases the temporary native reference.</summary>
        public void Dispose() => Native.UnrefVariant(Handle);
    }

    /// <summary>Unexports the tray before releasing its callback table. The GTK application owns the connection.</summary>
    public void Dispose()
    {
        if (_disposed) { return; }
        _disposed = true;
        Available = false;
        if (_watcherSubscription != 0) { _connection.SignalUnsubscribe(_watcherSubscription); }
        if (_hostSubscription != 0) { _connection.SignalUnsubscribe(_hostSubscription); }
        if (_menuId != 0) { _connection.UnregisterObject(_menuId); }
        if (_itemId != 0) { _connection.UnregisterObject(_itemId); }
        if (_vtable != 0) { Marshal.FreeHGlobal(_vtable); }
    }

    /// <summary>Uses GIO's stable callback table ABI, available with Ubuntu 24.04's GLib version.</summary>
    private static class Native
    {
        private const string Gio = "libgio-2.0.so.0";
        private const string GLib = "libglib-2.0.so.0";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void MethodCall(nint connection, nint sender, nint path, nint interfaceName, nint method,
            nint arguments, nint invocation, nint userData);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate nint GetProperty(nint connection, nint sender, nint path, nint interfaceName, nint property,
            nint error, nint userData);

        [StructLayout(LayoutKind.Sequential)]
        internal readonly struct InterfaceVTable(nint methodCall, nint getProperty)
        {
            public readonly nint MethodCall = methodCall;
            public readonly nint GetProperty = getProperty;
            public readonly nint SetProperty = 0;
            public readonly nint Padding0 = 0;
            public readonly nint Padding1 = 0;
            public readonly nint Padding2 = 0;
            public readonly nint Padding3 = 0;
            public readonly nint Padding4 = 0;
            public readonly nint Padding5 = 0;
            public readonly nint Padding6 = 0;
            public readonly nint Padding7 = 0;
        }

        [DllImport(Gio, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_dbus_connection_register_object")]
        internal static extern uint RegisterObject(nint connection, [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
            nint info, nint vtable, nint userData, nint free, out nint error);

        [DllImport(Gio, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_dbus_method_invocation_return_value")]
        internal static extern void ReturnValue(nint invocation, nint parameters);

        [DllImport(Gio, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_dbus_method_invocation_return_dbus_error")]
        internal static extern void ReturnError(nint invocation, [MarshalAs(UnmanagedType.LPUTF8Str)] string name,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string message);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_error_free")]
        internal static extern void FreeError(nint error);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_ref")]
        internal static extern nint RefVariant(nint variant);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_unref")]
        internal static extern void UnrefVariant(nint variant);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_get_child_value")]
        internal static extern nint ChildValue(nint variant, nuint index);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_n_children")]
        internal static extern nuint ChildCount(nint variant);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_get_int32")]
        internal static extern int ReadInt(nint variant);

        [DllImport(GLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "g_variant_get_string")]
        internal static extern nint ReadString(nint variant, nint length);
    }
}
