using Vitreum.Social;
using Xunit;
namespace Vitreum.Social.Tests;
public sealed class SocialOperatingPlaneTests
{
    [Fact]
    public void CursorsStayOpaqueAndBounded()
    {
        var request = new SocialPageRequest("opaque+/=cursor", 100); request.Validate();
        Assert.Equal("opaque+/=cursor", request.Cursor);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SocialPageRequest(Size: 101).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SocialPageRequest(new string('x',4097)).Validate());
    }
    [Fact]
    public void CommandKeysAreStableAndTenantSpecific()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal(SocialOutboundCommand.Key(tenant,"publish:1"), SocialOutboundCommand.Key(tenant,"publish:1"));
        Assert.NotEqual(SocialOutboundCommand.Key(tenant,"publish:1"), SocialOutboundCommand.Key(Guid.NewGuid(),"publish:1"));
    }
    [Fact]
    public void RegistryUsesTypedCanonicalContractsAndClassifiesProviderFields()
    {
        var entries = ZernioWebhookContractRegistry.Events;
        Assert.Equal(35, entries.Count);
        Assert.DoesNotContain("account.reconnected", entries.Keys);
        Assert.All(entries.Values, entry =>
        {
            Assert.True(entry.DeliveryType.IsSubclassOf(typeof(ZernioWebhookDelivery)));
            Assert.All(entry.EventType.GetProperties(), property =>
                Assert.DoesNotContain(property.PropertyType, new[] { typeof(object), typeof(System.Text.Json.JsonElement), typeof(System.Text.Json.JsonDocument) }));
        });

        var contracts = typeof(ZernioWebhookDelivery).Assembly.GetTypes()
            .Where(type => type == typeof(ZernioWebhookDelivery) ||
                type.GetProperties().Any(property =>
                    Attribute.IsDefined(property, typeof(WebhookFieldAttribute))));
        foreach (var contract in contracts)
        {
            Assert.All(contract.GetProperties(), property =>
            {
                var policy = Assert.Single(property.GetCustomAttributes(typeof(WebhookFieldAttribute), true));
                if (Assert.IsType<WebhookFieldAttribute>(policy).Purpose == WebhookFieldPurpose.Drop)
                {
                    Assert.False(string.IsNullOrWhiteSpace(((WebhookFieldAttribute)policy).Reason));
                }
            });
        }
    }

    [Fact]
    public void ApplicationServicesDependOnlyOnNeutralProviderContracts()
    {
        foreach (var type in new[] { typeof(InstagramConnectionService), typeof(InstagramOperatingPlane), typeof(SocialCommandExecutor) })
            foreach (var constructor in type.GetConstructors())
                Assert.DoesNotContain(constructor.GetParameters(), p => p.ParameterType.Name.Contains("Zernio", StringComparison.Ordinal));
    }
}
