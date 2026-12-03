using Xunit;
using Starward.Linux.Tray;
using Tmds.DBus.Protocol;

namespace Starward.Tests.Tray;

public class StatusNotifierItemHostTests
{
    [Fact]
    public void BuildProperties_ContainsExpectedValues()
    {
        var host = new StatusNotifierItemHost(new TrayItemInfo("starward", "Starward", "starward-icon"));

        var properties = host.BuildProperties();

        Assert.Equal(VariantValue.String("starward"), properties["Id"]);
        Assert.Equal(VariantValue.String("Starward"), properties["Title"]);
        Assert.Equal(VariantValue.String("Active"), properties["Status"]);
        Assert.Equal(VariantValue.String("ApplicationStatus"), properties["Category"]);
        Assert.Equal(VariantValue.String("starward-icon"), properties["IconName"]);
        Assert.Equal(VariantValue.ObjectPath(new ObjectPath("/MenuBar")), properties["Menu"]);
        Assert.Equal(VariantValue.Bool(false), properties["ItemIsMenu"]);
    }

    [Fact]
    public void ServiceName_UsesPid()
    {
        Assert.Equal("org.kde.StatusNotifierItem-1234-1", TrayService.GetServiceName(1234));
    }

    [Fact]
    public void Introspection_DeclaresInterfaceAndProperties()
    {
        string xml = System.Text.Encoding.UTF8.GetString(StatusNotifierItemHost.IntrospectionBytes);

        Assert.Contains("org.kde.StatusNotifierItem", xml);
        Assert.Contains("name=\"Activate\"", xml);
        Assert.Contains("name=\"IconName\"", xml);
    }

    [Fact]
    public void Host_PathIsStatusNotifierItem()
    {
        var host = new StatusNotifierItemHost(TrayItemInfo.Default);

        Assert.Equal("/StatusNotifierItem", host.Path);
        Assert.False(host.HandlesChildPaths);
    }
}
