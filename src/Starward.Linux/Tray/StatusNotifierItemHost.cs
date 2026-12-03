using System.Text;
using Tmds.DBus.Protocol;

namespace Starward.Linux.Tray;

/// <summary>
/// 导出 <c>org.kde.StatusNotifierItem</c> 对象（属性 + 交互方法）。
/// 供 <see cref="TrayService"/> 挂到会话总线。
/// </summary>
public sealed class StatusNotifierItemHost : IPathMethodHandler
{
    public const string InterfaceName = "org.kde.StatusNotifierItem";

    private const string IntrospectionXml = """
        <interface name="org.kde.StatusNotifierItem">
          <method name="Activate"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
          <method name="SecondaryActivate"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
          <method name="ContextMenu"><arg name="x" type="i" direction="in"/><arg name="y" type="i" direction="in"/></method>
          <method name="Scroll"><arg name="delta" type="i" direction="in"/><arg name="orientation" type="s" direction="in"/></method>
          <property name="Id" type="s" access="read"/>
          <property name="Title" type="s" access="read"/>
          <property name="Status" type="s" access="read"/>
          <property name="Category" type="s" access="read"/>
          <property name="IconName" type="s" access="read"/>
          <property name="Menu" type="o" access="read"/>
          <property name="ItemIsMenu" type="b" access="read"/>
        </interface>
        """;

    public StatusNotifierItemHost(TrayItemInfo info)
    {
        Info = info;
    }

    public TrayItemInfo Info { get; }

    public string Path => "/StatusNotifierItem";

    public bool HandlesChildPaths => false;

    public event EventHandler? Activated;

    public event EventHandler? SecondaryActivated;

    public event EventHandler? ContextMenuRequested;

    public event EventHandler<int>? Scrolled;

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
            context.ReplyIntrospectXml(
                new[] { (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(IntrospectionXml) },
                Array.Empty<string>());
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
                        string property = body.ReadString();
                        using MessageWriter writer = context.CreateReplyWriter("v");
                        WriteVariant(writer, property);
                        context.Reply(writer.CreateMessage());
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
            case "Activate":
                Activated?.Invoke(this, EventArgs.Empty);
                ReplyEmpty(context);
                return;
            case "SecondaryActivate":
                SecondaryActivated?.Invoke(this, EventArgs.Empty);
                ReplyEmpty(context);
                return;
            case "ContextMenu":
                ContextMenuRequested?.Invoke(this, EventArgs.Empty);
                ReplyEmpty(context);
                return;
            case "Scroll":
                {
                    var body = request.GetBodyReader();
                    int delta = body.ReadInt32();
                    Scrolled?.Invoke(this, delta);
                    ReplyEmpty(context);
                }
                return;
        }

        context.ReplyUnknownMethodError();
    }

    private static void ReplyEmpty(MethodContext context)
    {
        using MessageWriter writer = context.CreateReplyWriter(string.Empty);
        context.Reply(writer.CreateMessage());
    }

    public Dictionary<string, VariantValue> BuildProperties()
    {
        return new Dictionary<string, VariantValue>
        {
            ["Id"] = VariantValue.String(Info.Id),
            ["Title"] = VariantValue.String(Info.Title),
            ["Status"] = VariantValue.String(Info.Status),
            ["Category"] = VariantValue.String(Info.Category),
            ["IconName"] = VariantValue.String(Info.IconName),
            ["Menu"] = VariantValue.ObjectPath(new ObjectPath(Info.MenuPath)),
            ["ItemIsMenu"] = VariantValue.Bool(Info.ItemIsMenu),
        };
    }

    private void WriteVariant(MessageWriter writer, string property)
    {
        switch (property)
        {
            case "Id": writer.WriteVariantString(Info.Id); break;
            case "Title": writer.WriteVariantString(Info.Title); break;
            case "Status": writer.WriteVariantString(Info.Status); break;
            case "Category": writer.WriteVariantString(Info.Category); break;
            case "IconName": writer.WriteVariantString(Info.IconName); break;
            case "Menu": writer.WriteVariantObjectPath(Info.MenuPath); break;
            case "ItemIsMenu": writer.WriteVariantBool(Info.ItemIsMenu); break;
            default: writer.WriteVariantString(string.Empty); break;
        }
    }

    public static byte[] IntrospectionBytes { get; } = Encoding.UTF8.GetBytes(IntrospectionXml);
}
