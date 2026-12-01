namespace fuge.Parsing;

public record struct Source(string Path, string Text)
{
    public static Source FromFile(string path)
    {
        return new Source(path, File.ReadAllText(path));
    }

    public readonly (int Line, int Column) PositionFromSource(TextSpan span)
    {
        var prefix = this.Text[..span.Start];
        var line = 1;
        var previousNewLine = -1;
        for (var index = 0; index < prefix.Length; index++)
        {
            if (prefix[index] == '\n')
            {
                line++;
                previousNewLine = index;
            }
        }

        var column = span.Start - previousNewLine;
        return (line, column);
    }
}
