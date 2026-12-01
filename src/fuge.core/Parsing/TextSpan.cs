namespace fuge.Parsing;

public readonly struct TextSpan
{
    public int Start { get; }
    public int End { get; }
    public int Length => End - Start;

    public TextSpan(int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "End must not precede start.");
        }

        Start = start;
        End = end;
    }
}
