using Shouldly;
using Void.Core.Services.Security;

namespace Void.UnitTest.Services.Security;

public sealed class SecurityUnitFixture : UnitTestBase
{
    [Theory]
    [InlineData("api/security/roles/", "/api/security/roles")]
    [InlineData("  /API/Security/Roles/{id:guid}/  ", "/api/security/roles/{id:guid}")]
    [InlineData("/", "/")]
    public void PermissionService_NormalizeEndpoint_StandardizesCaseAndSlashes(string raw, string expected)
    {
        PermissionService.NormalizeEndpoint(raw).ShouldBe(expected);
    }

    [Theory]
    [InlineData("  Order-Service  ", "default", "order-service")]
    [InlineData("", "billing_service", "billing_service")]
    [InlineData(null, "  Billing.Api ", "billing.api")]
    public void SecurityEndpointNormalizer_NormalizeServiceName_AppliesTrimLowercaseAndFallback(
        string? raw, string fallback, string expected)
    {
        SecurityEndpointNormalizer.NormalizeServiceName(raw, fallback).ShouldBe(expected);
    }

    [Fact]
    public void RoleService_CollectDescendants_FindsAllNestedChildren()
    {
        var root = Guid.NewGuid();
        var child1 = Guid.NewGuid();
        var child2 = Guid.NewGuid();
        var grandChild = Guid.NewGuid();
        var unrelated = Guid.NewGuid();

        var descendants = RoleService.CollectDescendants(root, [
            (root, Guid.Empty),
            (child1, root),
            (child2, root),
            (grandChild, child1),
            (unrelated, Guid.Empty)
        ]);

        descendants.ShouldBe([child1, child2, grandChild], ignoreOrder: true);
    }
}
