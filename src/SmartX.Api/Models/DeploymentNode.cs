namespace SmartX.Api.Models;

public sealed record DeploymentNode(
    string Name,
    string NodeType,
    bool IsConfigured,
    List<DeploymentNode>? Children);

public sealed record ValidationIssue(string Path, string Message);
public sealed record DeploymentValidationResult(bool IsValid, int NodesVisited, int MaxDepth, IReadOnlyList<ValidationIssue> Issues);
