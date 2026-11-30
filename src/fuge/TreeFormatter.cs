namespace fuge;

public class TreeFormatter(TextWriter output)
{

    public static void Write(Node node, TextWriter output)
    {
        var formatter = new TreeFormatter(output);
        formatter.Format(node, "", true);
    }

    public TextWriter Output { get; } = output;

    // Constants for drawing lines and spaces
    private const string _cross = " ├─";
    private const string _corner = " └─";
    private const string _vertical = " │ ";
    private const string _space = "   ";



    private void Format(Node node, string indent, bool isLast)
    {
        Output.Write(indent);
        Output.Write(isLast ? _corner : _cross);
        Output.WriteLine(node.NodeLabel);

        for (int i = 0; i < node.Children.Count; i++)
        {
            var child = node.Children[i];
            bool last = i == node.Children.Count - 1;
            Format(child, indent + (isLast ? _space : _vertical), last);
        }
    }
}