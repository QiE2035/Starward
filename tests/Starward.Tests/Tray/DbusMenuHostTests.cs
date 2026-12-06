using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Starward.Linux.Tray;
using Tmds.DBus.Protocol;
using Xunit;

namespace Starward.Tests.Tray;

/// <summary>
/// Talks to <see cref="DbusMenuHost"/> over a real bus: the panel is just another client, so a second
/// connection calling the same methods proves the exported object is usable.
/// </summary>
public class DbusMenuHostTests
{
    private static bool Enabled => Environment.GetEnvironmentVariable("STARWARD_DBUS") == "1";


    private static async Task<(DBusConnection Server, DBusConnection Client, string Name)> ConnectAsync(DbusMenuHost host)
    {
        var server = new DBusConnection(DBusAddress.Session);
        await server.ConnectAsync();
        string name = $"org.kde.StatusNotifierItem-{Environment.ProcessId}-{Guid.NewGuid():N}";
        await server.RequestNameAsync(name, new RequestNameOptions());
        await Task.Delay(200);
        server.AddMethodHandler(host);

        var client = new DBusConnection(DBusAddress.Session);
        await client.ConnectAsync();
        return (server, client, name);
    }


    /// <summary>
    /// Writes and sends one call. The body is written here, never in a delegate: MessageWriter carries its
    /// write offset, so a copy taken for a callback would leave the buffer short of what the header promises
    /// and the bus would drop the connection.
    /// </summary>
    private static async Task<Message> GetLayoutAsync(DBusConnection client, string name, int parentId)
    {
        MessageBuffer buffer;
        using (MessageWriter writer = client.GetMessageWriter())
        {
            writer.WriteMethodCallHeader(name, "/MenuBar", DbusMenuHost.InterfaceName, "GetLayout", "iias", MessageFlags.None);
            writer.WriteInt32(parentId);
            writer.WriteInt32(-1);
            writer.WriteArray(Array.Empty<string>());
            buffer = writer.CreateMessage();
        }
        return await client.CallMethodAsync(buffer, static (msg, _) => msg);
    }


    private static async Task<Message> ClickAsync(DBusConnection client, string name, int id)
    {
        MessageBuffer buffer;
        using (MessageWriter writer = client.GetMessageWriter())
        {
            writer.WriteMethodCallHeader(name, "/MenuBar", DbusMenuHost.InterfaceName, "Event", "isvu", MessageFlags.None);
            writer.WriteInt32(id);
            writer.WriteString("clicked");
            writer.WriteVariantString(string.Empty);
            writer.WriteUInt32(0);
            buffer = writer.CreateMessage();
        }
        return await client.CallMethodAsync(buffer, static (msg, _) => msg);
    }


    [Fact]
    public void Properties_describe_a_flat_menu()
    {
        var host = new DbusMenuHost(new[] { new MenuItem(1, "打开", "show"), MenuItem.Separator(2) });

        Assert.Equal("/MenuBar", host.Path);
        Dictionary<string, VariantValue> properties = host.BuildProperties();
        Assert.Equal(3u, properties["Version"].GetUInt32());
        Assert.Equal("ltr", properties["TextDirection"].GetString());
        Assert.Equal("normal", properties["Status"].GetString());
    }


    [Fact]
    public void Actions_are_readable_by_id()
    {
        var host = new DbusMenuHost(new[] { new MenuItem(1, "打开", "show"), MenuItem.Separator(2), new MenuItem(3, "退出", "quit") });

        Assert.Equal("show", host.ActionOf(1));
        Assert.Null(host.ActionOf(2));
        Assert.Equal("quit", host.ActionOf(3));
        Assert.Null(host.ActionOf(99));
    }


    [Fact]
    public async Task GetLayout_answers_with_a_node_tree()
    {
        if (!Enabled)
        {
            return;
        }

        var host = new DbusMenuHost(new[] { new MenuItem(1, "打开 Starward", "show"), MenuItem.Separator(2), new MenuItem(3, "退出", "quit") });
        (DBusConnection server, DBusConnection client, string name) = await ConnectAsync(host);
        try
        {
            Message reply = await GetLayoutAsync(client, name, 0);

            Assert.Equal("u(ia{sv}av)", reply.SignatureAsString);
            Assert.Equal(1u, reply.GetBodyReader().ReadUInt32());      // revision
        }
        finally
        {
            server.Dispose();
            client.Dispose();
        }
    }


    [Fact]
    public async Task GetProperty_returns_a_label()
    {
        if (!Enabled)
        {
            return;
        }

        var host = new DbusMenuHost(new[] { new MenuItem(1, "打开 Starward", "show") });
        (DBusConnection server, DBusConnection client, string name) = await ConnectAsync(host);
        try
        {
            MessageBuffer buffer;
            using (MessageWriter writer = client.GetMessageWriter())
            {
                writer.WriteMethodCallHeader(name, "/MenuBar", DbusMenuHost.InterfaceName, "GetProperty", "is", MessageFlags.None);
                writer.WriteInt32(1);
                writer.WriteString("label");
                buffer = writer.CreateMessage();
            }

            Message reply = await client.CallMethodAsync(buffer, static (msg, _) => msg);
            Assert.Equal("v", reply.SignatureAsString);
            Assert.Equal("打开 Starward", reply.GetBodyReader().ReadVariantValue().GetString());
        }
        finally
        {
            server.Dispose();
            client.Dispose();
        }
    }


    [Fact]
    public async Task A_clicked_row_raises_its_action()
    {
        if (!Enabled)
        {
            return;
        }

        var host = new DbusMenuHost(new[] { new MenuItem(1, "打开 Starward", "show"), new MenuItem(3, "退出", "quit") });
        string? fired = null;
        host.ActionInvoked += (_, action) => fired = action;

        (DBusConnection server, DBusConnection client, string name) = await ConnectAsync(host);
        try
        {
            await ClickAsync(client, name, 3);

            for (int i = 0; i < 40 && fired is null; i++)
            {
                await Task.Delay(25);
            }

            Assert.Equal("quit", fired);
        }
        finally
        {
            server.Dispose();
            client.Dispose();
        }
    }
}
