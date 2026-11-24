using SmartX.Api.Models;

namespace SmartX.Api.Services;

public sealed class DeploymentValidator
{
    private const int MaximumDepth = 32;

    public DeploymentValidationResult Validate(DeploymentNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var issues = new List<ValidationIssue>();
        var visited = 0;
        var maxDepth = 0;
        ValidateRecursive(root, root.Name, 0, issues, ref visited, ref maxDepth);
        return new DeploymentValidationResult(issues.Count == 0, visited, maxDepth, issues);
    }

    private static void ValidateRecursive(
        DeploymentNode node,
        string path,
        int depth,
        List<ValidationIssue> issues,
        ref int visited,
        ref int maxDepth)
    {
        visited++;
        maxDepth = Math.Max(maxDepth, depth);

        if (depth > MaximumDepth)
        {
            issues.Add(new ValidationIssue(path, $"Configuration exceeds the safe maximum depth of {MaximumDepth}."));
            return;
        }

        if (string.IsNullOrWhiteSpace(node.Name))
            issues.Add(new ValidationIssue(path, "Every deployment node requires a name."));
        if (string.IsNullOrWhiteSpace(node.NodeType))
            issues.Add(new ValidationIssue(path, "Every deployment node requires a node type."));
        if (!node.IsConfigured)
            issues.Add(new ValidationIssue(path, "Node is present but is not safely configured."));

        if (node.Children is null || node.Children.Count == 0) return; // recursive base case
        if (node.Children.Count > 250)
        {
            issues.Add(new ValidationIssue(path, "A deployment node cannot have more than 250 direct children."));
            return;
        }

        foreach (var child in node.Children)
        {
            if (child is null)
            {
                issues.Add(new ValidationIssue(path, "Null child nodes are not allowed."));
                continue;
            }
            var childName = string.IsNullOrWhiteSpace(child.Name) ? "<unnamed>" : child.Name;
            ValidateRecursive(child, $"{path} -> {childName}", depth + 1, issues, ref visited, ref maxDepth);
        }
    }
}
