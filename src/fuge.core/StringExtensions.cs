public static class StringExtensions
{
    public static string EscapeControlChars(this string str)
    {
        return string.Create(str.Length, str, (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = source[i] < 32 ? (char)(0x2400 + source[i]) : source[i];
            }
        });
    }
}