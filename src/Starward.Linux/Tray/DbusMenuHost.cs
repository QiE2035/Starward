using System.Text;
using Tmds.DBus.Protocol;

namespace Starward.Linux.Tray;

/// <summary>One row of the tray menu.</summary>
public sealed record MenuItem(int Id, string Label, string? Action = null, bool IsSeparator = false)
{
    public static MenuItem Separator(int id) => new(id, string.Empty, null, true);

    /// <summary>The properties DBusMenu asks for by default: what to draw and whether it can be clicked.</summary>
    public Dictionary<string, VariantValue> Properties()
    {
        if (IsSeparator)
        {
            return new Dictionary<string, VariantValue> { ["type"] = VariantValue.String("separator") };
        }
        var values = new Dictionary<string, VariantValue>
        {
            ["label"] = VariantValue.String(Label),
            ["enabled"] = VariantValue.Bool(true),
            ["visible"] = VariantValue.Bool(true),
        };
        return values;
    }
}


/// <summary>
/// Exports <c>com.canonical.dbusmenu</c>, which is how a StatusNotifierItem offers a right-click menu. The item
/// itself only advertises the object path; the panel then talks to this interface: it asks for the layout, and
/// reports clicks back as <c>Event</c> calls.
/// </summary>
public sealed class DbusMenuHost : IPathMethodHandler
{
    public const string InterfaceName = "com.canonical.dbusmenu";

    /// <summary>Signature of one node: (id, properties, children).</summary>
    private const string LayoutSignature = "(ia{sv}av)";

    private const string IntrospectionXml = """
        <interface name="com.canonical.dbusmenu">
          <method name="GetLayout">
            <arg name="parentId" type="i" direction="in"/>
            <arg name="recursionDepth" type="i" direction="in"/>
            <arg name="propertyNames" type="as" direction="in"/>
            <arg name="revision" type="u" direction="out"/>
            <arg name="layout" type="(ia{sv}av)" direction="out"/>
          </method>
          <method name="GetGroupProperties">
            <arg name="ids" type="ai" direction="in"/>
            <arg name="propertyNames" type="as" direction="in"/>
            <arg name="properties" type="a(ia{sv})" direction="out"/>
          </method>
          <method name="GetProperty">
            <arg name="id" type="i" direction="in"/>
            <arg name="name" type="s" direction="in"/>
            <arg name="value" type="v" direction="out"/>
          </method>
          <method name="Event">
            <arg name="id" type="i" direction="in"/>
            <arg name="eventId" type="s" direction="in"/>
            <arg name="data" type="v" direction="in"/>
            <arg name="timestamp" type="u" direction="in"/>
          </method>
          <method name="EventGroup">
            <arg name="events" type="a(isvu)" direction="in"/>
            <arg name="idErrors" type="ai" direction="out"/>
          </method>
          <method name="AboutToShow">
            <arg name="id" type="i" direction="in"/>
            <arg name="needUpdate" type="b" direction="out"/>
          </method>
          <method name="AboutToShowGroup">
            <arg name="ids" type="ai" direction="in"/>
            <arg name="updatesNeeded" type="ai" direction="out"/>
            <arg name="idErrors" type="ai" direction="out"/>
          </method>
          <signal name="ItemsPropertiesUpdated">
            <arg name="updatedProps" type="a(ia{sv})"/>
            <arg name="removedProps" type="a(ias)"/>
          </signal>
          <signal name="LayoutUpdated">
            <arg name="revision" type="u"/>
            <arg name="parent" type="i"/>
          </signal>
          <property name="Version" type="u" access="read"/>
          <property name="TextDirection" type="s" access="read"/>
          <property name="Status" type="s" access="read"/>
          <property name="IconThemePath" type="as" access="read"/>
        </interface>
        """;

    private readonly IReadOnlyList<MenuItem> _items;
    private readonly Dictionary<int, MenuItem> _byId;


    public DbusMenuHost(IReadOnlyList<MenuItem> items, string path = "/MenuBar")
    {
        _items = items;
        Path = path;
        _byId = items.ToDictionary(x => x.Id);
    }


    public string Path { get; }

    public bool HandlesChildPaths => false;

    public uint Revision { get; private set; } = 1;


    /// <summary>Raised when the panel reports a click on an item that carries an action name.</summary>
    public event EventHandler<string>? ActionInvoked;


    public async ValueTask HandleMethodAsync(MethodContext context)
    {
        try
        {
            HandleCore(context);
        }
        catch (Exception ex)
        {
            if (!context.ReplySent)
            {
                context.ReplyError("org.freedesktop.DBus.Error.Failed", ex.Message);
            }
        }
        await ValueTask.CompletedTask;
    }


    private void HandleCore(MethodContext context)
    {
        Message request = context.Request;

        if (context.IsDBusIntrospectRequest)
        {
            context.ReplyIntrospectXml(new[] { (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(IntrospectionXml) }, []);
            return;
        }

        if (context.IsPropertiesInterfaceRequest)
        {
            switch (request.MemberAsString)
            {
                case "GetAll":
                    using (MessageWriter writer = context.CreateReplyWriter("a{sv}"))
                    {
                        writer.WriteDictionary(BuildProperties());
                        context.Reply(writer.CreateMessage());
                    }
                    return;
                case "Get":
                    {
                        var body = request.GetBodyReader();
                        body.ReadString();
                        string name = body.ReadString();
                        using (MessageWriter writer = context.CreateReplyWriter("v"))
                        {
                            // Written inline: MessageWriter carries its own offset, so a helper would
                            // serialise into a copy and the reply would arrive truncated.
                            switch (name)
                            {
                                case "Version":
                                    writer.WriteVariantUInt32(3);
                                    break;
                                case "TextDirection":
                                    writer.WriteVariantString("ltr");
                                    break;
                                case "Status":
                                    writer.WriteVariantString("normal");
                                    break;
                                case "IconThemePath":
                                    writer.WriteSignature("as");
                                    writer.WriteArray(Array.Empty<string>());
                                    break;
                                default:
                                    writer.WriteVariantString(string.Empty);
                                    break;
                            }
                            context.Reply(writer.CreateMessage());
                        }
                    }
                    return;
                case "Set":
                    using (MessageWriter writer = context.CreateReplyWriter(string.Empty))
                    {
                        context.Reply(writer.CreateMessage());
                    }
                    return;
            }
        }

        switch (request.MemberAsString)
        {
            case "GetLayout":
                {
                    var body = request.GetBodyReader();
                    int parentId = body.ReadInt32();
                    body.ReadInt32();          // recursionDepth: the menu is flat, so it never matters
                    body.ReadArrayOfString();  // propertyNames: empty means "the usual set"
                    // Everything is written in one scope on purpose: MessageWriter is a ref struct, so
                    // handing it to a helper hands over a copy whose write offset then runs ahead of ours.
                    MessageBuffer reply;
                    using (MessageWriter writer = context.CreateReplyWriter("u(ia{sv}av)"))
                    {
                        writer.WriteUInt32(Revision);
                        writer.WriteStructureStart();
                        writer.WriteInt32(parentId == RootId ? RootId : parentId);
                        writer.WriteDictionary(new Dictionary<string, VariantValue>());
                        ArrayStart children = writer.WriteArrayStart(DBusType.Variant);
                        foreach (MenuItem item in ChildrenOf(parentId))
                        {
                            writer.WriteSignature(LayoutSignature);
                            writer.WriteStructureStart();
                            writer.WriteInt32(item.Id);
                            writer.WriteDictionary(item.Properties());
                            ArrayStart none = writer.WriteArrayStart(DBusType.Variant);
                            writer.WriteArrayEnd(none);
                        }
                        writer.WriteArrayEnd(children);
                        reply = writer.CreateMessage();
                    }
                    context.Reply(reply);
                }
                return;
            case "GetGroupProperties":
                {
                    var body = request.GetBodyReader();
                    int[] ids = body.ReadArrayOfInt32();
                    body.ReadArrayOfString();
                    using (MessageWriter writer = context.CreateReplyWriter("a(ia{sv})"))
                    {
                        ArrayStart list = writer.WriteArrayStart(DBusType.Struct);
                        foreach (int id in ids)
                        {
                            if (!_byId.TryGetValue(id, out MenuItem? item))
                            {
                                continue;
                            }
                            writer.WriteStructureStart();
                            writer.WriteInt32(id);
                            writer.WriteDictionary(item.Properties());
                        }
                        writer.WriteArrayEnd(list);
                        context.Reply(writer.CreateMessage());
                    }
                }
                return;
            case "GetProperty":
                {
                    var body = request.GetBodyReader();
                    int id = body.ReadInt32();
                    string name = body.ReadString();
                    using (MessageWriter writer = context.CreateReplyWriter("v"))
                    {
                        if (_byId.TryGetValue(id, out MenuItem? item) && item.Properties().TryGetValue(name, out VariantValue value))
                        {
                            writer.WriteVariant(value);
                        }
                        else
                        {
                            writer.WriteVariantString(string.Empty);
                        }
                        context.Reply(writer.CreateMessage());
                    }
                }
                return;
            case "Event":
                {
                    var body = request.GetBodyReader();
                    int id = body.ReadInt32();
                    string eventId = body.ReadString();
                    body.ReadVariantValue();
                    body.ReadUInt32();
                    HandleEvent(id, eventId);
                    ReplyEmpty(context);
                }
                return;
            case "EventGroup":
                {
                    var body = request.GetBodyReader();
                    var events = new List<(int Id, string Event)>();
                    ArrayEnd end = body.ReadArrayStart(DBusType.Struct);
                    while (body.HasNext(end))
                    {
                        int id = body.ReadInt32();
                        events.Add((id, body.ReadString()));
                        body.ReadVariantValue();
                        body.ReadUInt32();
                    }
                    using (MessageWriter writer = context.CreateReplyWriter("ai"))
                    {
                        // An empty id error list means every event was understood.
                        writer.WriteArray(Array.Empty<int>());
                        context.Reply(writer.CreateMessage());
                    }
                    foreach ((int id, string name) in events)
                    {
                        HandleEvent(id, name);
                    }
                }
                return;
            case "AboutToShow":
                {
                    var body = request.GetBodyReader();
                    body.ReadInt32();
                    using MessageWriter writer = context.CreateReplyWriter("b");
                    writer.WriteBool(false);   // nothing changes between openings
                    context.Reply(writer.CreateMessage());
                }
                return;
            case "AboutToShowGroup":
                {
                    var body = request.GetBodyReader();
                    body.ReadArrayOfInt32();
                    using MessageWriter writer = context.CreateReplyWriter("aiai");
                    writer.WriteArray(Array.Empty<int>());
                    writer.WriteArray(Array.Empty<int>());
                    context.Reply(writer.CreateMessage());
                }
                return;
        }

        context.ReplyUnknownMethodError();
    }


    /// <summary>The id of the invisible root: the layout request always starts here.</summary>
    public const int RootId = 0;


    /// <summary>The rows the panel draws under <paramref name="parentId"/>; only the root has children here.</summary>
    private IReadOnlyList<MenuItem> ChildrenOf(int parentId) => parentId == RootId ? _items : Array.Empty<MenuItem>();


    private void HandleEvent(int id, string eventId)
    {
        if (eventId is not ("clicked" or "activated"))
        {
            return;
        }
        if (_byId.TryGetValue(id, out MenuItem? item) && item.Action is { Length: > 0 } action)
        {
            ActionInvoked?.Invoke(this, action);
        }
    }


    /// <summary>The action of an item, or null; the app uses this to map ids to what it should do.</summary>
    public string? ActionOf(int id) => _byId.TryGetValue(id, out MenuItem? item) ? item.Action : null;


    public Dictionary<string, VariantValue> BuildProperties() => new()
    {
        ["Version"] = VariantValue.UInt32(3),
        ["TextDirection"] = VariantValue.String("ltr"),
        ["Status"] = VariantValue.String("normal"),
        ["IconThemePath"] = VariantValue.Array(Array.Empty<string>()),
    };








    private static void ReplyEmpty(MethodContext context)
    {
        using MessageWriter writer = context.CreateReplyWriter(string.Empty);
        context.Reply(writer.CreateMessage());
    }
}
