using SmartX.Api.Models;
using SmartX.Api.Services;

namespace SmartX.Api.Tests;

public sealed class DeploymentValidatorTests
{
    [Fact]
    public void Recursive_Validation_Accepts_Configured_Tree()
    {
        var root = new DeploymentNode("Facility A", "Facility", true,
        [
            new DeploymentNode("Zone 1", "Zone", true,
            [
                new DeploymentNode("Sub-Zone B", "SubZone", true,
                [
                    new DeploymentNode("ESP32-01", "Sensor", true, [])
                ])
            ])
        ]);

        var result = new DeploymentValidator().Validate(root);
        Assert.True(result.IsValid);
        Assert.Equal(4, result.NodesVisited);
        Assert.Equal(3, result.MaxDepth);
    }

    [Fact]
    public void Recursive_Validation_Reports_Unconfigured_Child_With_Path()
    {
        var root = new DeploymentNode("Facility A", "Facility", true,
        [new DeploymentNode("Zone 1", "Zone", false, [])]);
        var result = new DeploymentValidator().Validate(root);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, x => x.Path.Contains("Facility A -> Zone 1"));
    }
}
