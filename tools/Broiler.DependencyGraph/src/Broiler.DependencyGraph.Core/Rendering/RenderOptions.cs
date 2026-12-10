namespace Broiler.DependencyGraph.Core.Rendering;

public enum RenderMode
{
    Complete,
    Overview
}

public enum SvgEngine
{
    Auto,
    Graphviz,
    Builtin
}

public enum RankDirection
{
    LR,
    TB
}

public sealed record RenderOptions
{
    public RenderMode Mode { get; init; } = RenderMode.Complete;
    public int GroupDepth { get; init; } = 1;
    public bool? IncludeExternal { get; init; }
    public bool IncludeTransitive { get; init; } = false;
    public bool IncludeConditionalInactive { get; init; } = true;
    public bool IncludeTests { get; init; } = true;
    public string? TargetFrameworkFilter { get; init; }
    public RankDirection RankDirection { get; init; } = RankDirection.LR;
    public SvgEngine SvgEngine { get; init; } = SvgEngine.Auto;
    public string? GraphvizPath { get; init; }
    public string? Title { get; init; }

    public bool EffectiveIncludeExternal => IncludeExternal ?? (Mode == RenderMode.Complete);
}
