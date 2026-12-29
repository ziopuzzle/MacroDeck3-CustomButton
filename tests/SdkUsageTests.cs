using System.Reflection;
using System.Text.Json;
using MacroDeck.Plugin.Packaging.Versioning;
using MacroDeck.Plugin.Protocol.Limits;
using NUnit.Framework;

namespace Ziopuzzle.CustomButton.Tests;

public class SdkUsageTests
{
    [TestCase("3.0.0", false)]
    [TestCase("3.1.1", false)]
    [TestCase("3.1.2", true)]
    [TestCase("3.2.0", true)]
    public void ManifestRequiresMacroDeck312OrLater(string hostVersion, bool compatible)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "manifest.json")));
        var requirement = manifest.RootElement.GetProperty("compatibility").GetProperty("macroDeck").GetString();
        Assert.That(SemanticVersionRange.TryParse(requirement, out var range), Is.True);
        Assert.That(SemanticVersion.TryParse(hostVersion, out var host), Is.True);
        Assert.That(range!.Satisfies(host!), Is.EqualTo(compatible));
    }

    [Test] public void SharedEditorLimitsFitTheHostProtocol()
    {
        Assert.That(LayoutLimits.RenderNodes, Is.LessThanOrEqualTo(ProtocolLimits.MaxUiNodesPerTree));
        Assert.That(LayoutLimits.RenderBytes, Is.LessThan(ProtocolLimits.MaxUiTreeBytes));
        Assert.That(LayoutLimits.RenderBytes, Is.LessThan(LayoutLimits.PatchBytes));
        Assert.That(LayoutLimits.PatchBytes, Is.LessThan(ProtocolLimits.MaxUiPatchBytes));
    }

    [Test]
    public void ReportsCompleteDeprecatedApiUsageInsteadOfVersionInference()
    {
        var usage = typeof(CustomButtonIntegration).Assembly.GetCustomAttributesData()
            .Single(a => a.AttributeType.FullName == "MacroDeck.Sdk.Deprecation.MacroDeckSdkUsageAttribute");
        Assert.That(usage.ConstructorArguments[0].Value, Is.EqualTo("3.1.2.0"));
        var deprecatedApis = (IReadOnlyCollection<CustomAttributeTypedArgument>)usage.ConstructorArguments[1].Value!;
        Assert.That(deprecatedApis, Is.Empty);
        Assert.That(usage.NamedArguments.Single(a => a.MemberName == "Truncated").TypedValue.Value, Is.False);
    }
}

