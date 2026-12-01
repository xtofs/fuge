namespace fuge.Parsing;

public record struct Source(string Path, string Text)
{
    public static Source FromFile(string path)
    {
        return new Source(path, File.ReadAllText(path));
    }
}
