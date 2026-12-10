namespace Broiler.DependencyGraph.Core.Model;

public static class PathUtilities
{
    public static string NormalizeToPosix(string path)
        => path.Replace('\\', '/').TrimEnd('/');

    public static string ToRepoRelativePosix(string repoRoot, string fullPath)
    {
        var fullRoot = Path.GetFullPath(repoRoot);
        var fullTarget = Path.GetFullPath(fullPath);
        var rel = Path.GetRelativePath(fullRoot, fullTarget);
        return NormalizeToPosix(rel);
    }

    public static bool IsInsideDirectory(string rootDir, string candidatePath)
    {
        var fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var fullCandidate = Path.GetFullPath(candidatePath);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return fullCandidate.StartsWith(fullRoot, comparison)
            || string.Equals(fullCandidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                             fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                             comparison);
    }

    public static string MakeProjectNodeId(string repoRelativePosixPath)
        => $"proj:{NormalizeToPosix(repoRelativePosixPath)}";

    public static string MakeExternalPackageNodeId(string packageId)
        => $"pkg:{packageId.Trim().ToLowerInvariant()}";

    public static string MakeAmbiguousInternalPackageNodeId(string packageId)
        => $"internal-pkg:{packageId.Trim().ToLowerInvariant()}";

    public static string MakeUnresolvedProjectNodeId(string normalizedPath)
        => $"unresolved-proj:{NormalizeToPosix(normalizedPath)}";

    public static string MakeGroupId(string relativeGroupPath)
        => string.IsNullOrEmpty(relativeGroupPath) ? "group:root" : $"group:{NormalizeToPosix(relativeGroupPath)}";

    public static string MakeEdgeId(string sourceId, DependencyKind kind, string targetId)
        => $"edge:{sourceId}--{kind}-->{targetId}";

    public static string SanitizeDotId(string raw)
    {
        Span<char> buffer = stackalloc char[Math.Min(raw.Length, 256)];
        var sb = new System.Text.StringBuilder(raw.Length + 8);
        foreach (var ch in raw)
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_')
                sb.Append(ch);
            else
                sb.Append('_');
        }
        if (sb.Length == 0 || char.IsDigit(sb[0]))
            sb.Insert(0, 'n');
        return sb.ToString();
    }
}
