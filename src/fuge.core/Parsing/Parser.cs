namespace fuge.Parsing;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using fuge.AST;

public readonly record struct Parsed<T>(T Value, TextSpan Span);

public delegate bool TryParse<T>(
    ReadOnlySpan<Token> input,
    [MaybeNullWhen(false)] out Parsed<T> result,
    out ReadOnlySpan<Token> remaining);

public static class Parser
{
    public static TryParse<T> Lazy<T>(Func<TryParse<T>> parserFactory)
        => (input, out result, out remaining) => parserFactory()(input, out result, out remaining);

    public static TryParse<string> Expect(TokenClass expected)
        => (input, out result, out remaining) =>
    {
        if (!input.IsEmpty && input[0].Class == expected)
        {
            result = new Parsed<string>(input[0].Value, input[0].Span);
            remaining = input[1..];
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<string> Expect(params TokenClass[] expected)
        => (input, out result, out remaining) =>
    {
        if (!input.IsEmpty && expected.Contains(input[0].Class))
        {
            result = new Parsed<string>(input[0].Value, input[0].Span);
            remaining = input[1..];
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<T> Satisfy<T>(this TryParse<T> parser, Func<T, bool> predicate)
        => (input, out result, out remaining) =>
    {
        if (parser(input, out var parsed, out var rest) && predicate(parsed.Value))
        {
            result = parsed;
            remaining = rest;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<Unit> Keyword(
        string ident,
        StringComparison comparison = StringComparison.Ordinal)
        => Expect(TokenClass.IDENT, TokenClass.QNAME)
            .Satisfy(token => token.Equals(ident, comparison))
            .Select(_ => new Unit());

    public static TryParse<Unit> Punct(string punct)
        => Expect(TokenClass.PUNCT)
            .Satisfy(token => token.Equals(punct, StringComparison.Ordinal))
            .Select(_ => new Unit());

    public static TryParse<string> Spelling(
        string spelling,
        StringComparison comparison = StringComparison.Ordinal)
        => Expect(TokenClass.IDENT, TokenClass.QNAME)
            .Satisfy(token => token.Equals(spelling, comparison));

    public static TryParse<long> Integer
        => Expect(TokenClass.INT).Select(
            (value, _) => TryParseInteger(value, out var integer)
                ? integer
                : throw new InvalidOperationException($"Invalid integer token '{value}'."));

    public static TryParse<double> FloatingPoint
        => Expect(TokenClass.FLOAT).Select(
            (value, _) => double.TryParse(
                value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var floatingPoint)
                ? floatingPoint
                : throw new InvalidOperationException($"Invalid floating-point token '{value}'."));

    public static TryParse<Unit> EndOfInput
        => (input, out result, out remaining) =>
    {
        if (input.IsEmpty)
        {
            result = new Parsed<Unit>(new Unit(), Point(input));
            remaining = input;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    private static bool TryParseInteger(string value, out long result)
    {
        if (value.StartsWith("0x", StringComparison.Ordinal))
        {
            if (ulong.TryParse(
                    value.AsSpan(2),
                    NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture,
                    out var unsigned)
                && unsigned <= long.MaxValue)
            {
                result = (long)unsigned;
                return true;
            }

            result = default;
            return false;
        }

        return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result);
    }

    public static TryParse<T?> Maybe<T>(this TryParse<T> parser)
        => (input, out result, out remaining) =>
    {
        if (parser(input, out var parsed, out var rest))
        {
            result = new Parsed<T?>(parsed.Value, parsed.Span);
            remaining = rest;
            return true;
        }

        result = new Parsed<T?>(default, Point(input));
        remaining = input;
        return true;
    };

    public static TryParse<R> Select<T, R>(this TryParse<T> parser, Func<T, R> selector)
        => parser.Select((value, _) => selector(value));

    public static TryParse<R> Select<T, R>(this TryParse<T> parser, Func<T, TextSpan, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser(input, out var parsed, out var rest))
        {
            var value = selector(parsed.Value, parsed.Span);
            Locate(value, parsed.Span);
            result = new Parsed<R>(value, parsed.Span);
            remaining = rest;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Cast<T, R>(this TryParse<T> parser) where T : R
        => Select(parser, value => (R)value);

    public static TryParse<IReadOnlyList<T>> Many<T>(this TryParse<T> parser)
        => (input, out result, out remaining) =>
    {
        var values = new List<T>();
        var current = input;
        while (parser(current, out var parsed, out var rest))
        {
            if (rest.Length >= current.Length)
            {
                break;
            }

            values.Add(parsed.Value);
            current = rest;
        }

        result = new Parsed<IReadOnlyList<T>>(values, ConsumedSpan(input, current));
        remaining = current;
        return true;
    };

    public static TryParse<IReadOnlyList<T>> AtLeastOne<T>(this TryParse<T> parser)
        => Seq(
            parser,
            parser.Many(),
            (first, rest) => (IReadOnlyList<T>)new[] { first }.Concat(rest).ToArray());

    public static TryParse<IReadOnlyList<T>> Separated<T>(
        this TryParse<T> parser,
        TryParse<Unit> separator)
        => (input, out result, out remaining) =>
    {
        if (!parser(input, out var first, out var rest))
        {
            result = default;
            remaining = input;
            return false;
        }

        var values = new List<T> { first.Value };
        var current = rest;
        while (Seq(separator, parser, (_, value) => value)(current, out var value, out var next))
        {
            values.Add(value.Value);
            current = next;
        }

        result = new Parsed<IReadOnlyList<T>>(values, ConsumedSpan(input, current));
        remaining = current;
        return true;
    };

    public static TryParse<T> Never<T>(string message)
        => (input, out result, out remaining) =>
    {
        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<Token> AnyOf(params Token[] expectedTokens)
        => (input, out result, out remaining) =>
    {
        if (!input.IsEmpty && expectedTokens.Contains(input[0]))
        {
            result = new Parsed<Token>(input[0], input[0].Span);
            remaining = input[1..];
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<T> Alt<T>(params TryParse<T>[] parsers)
        => (input, out result, out remaining) =>
    {
        foreach (var parser in parsers)
        {
            if (parser(input, out result, out remaining))
            {
                return true;
            }
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<T> InParenthesis<T>(
        TryParse<Unit> open,
        TryParse<T> parser,
        TryParse<Unit> close)
        => Seq(open, parser, close, (_, value, _) => value);

    public static TryParse<R> Seq<S, T, R>(
        TryParse<S> parser1,
        TryParse<T> parser2,
        Func<S, T, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2))
        {
            result = CreateResult(selector(r1.Value, r2.Value), input, rem2);
            remaining = rem2;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Seq<S, T, U, R>(
        TryParse<S> parser1,
        TryParse<T> parser2,
        TryParse<U> parser3,
        Func<S, T, U, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3))
        {
            result = CreateResult(selector(r1.Value, r2.Value, r3.Value), input, rem3);
            remaining = rem3;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Seq<S, T, U, V, R>(
        TryParse<S> parser1,
        TryParse<T> parser2,
        TryParse<U> parser3,
        TryParse<V> parser4,
        Func<S, T, U, V, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3)
            && parser4(rem3, out var r4, out var rem4))
        {
            result = CreateResult(selector(r1.Value, r2.Value, r3.Value, r4.Value), input, rem4);
            remaining = rem4;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Seq<S, T, U, V, W, R>(
        TryParse<S> parser1,
        TryParse<T> parser2,
        TryParse<U> parser3,
        TryParse<V> parser4,
        TryParse<W> parser5,
        Func<S, T, U, V, W, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3)
            && parser4(rem3, out var r4, out var rem4)
            && parser5(rem4, out var r5, out var rem5))
        {
            result = CreateResult(
                selector(r1.Value, r2.Value, r3.Value, r4.Value, r5.Value),
                input,
                rem5);
            remaining = rem5;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Seq<S, T, U, V, W, X, R>(
        TryParse<S> parser1,
        TryParse<T> parser2,
        TryParse<U> parser3,
        TryParse<V> parser4,
        TryParse<W> parser5,
        TryParse<X> parser6,
        Func<S, T, U, V, W, X, R> selector)
        => (input, out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3)
            && parser4(rem3, out var r4, out var rem4)
            && parser5(rem4, out var r5, out var rem5)
            && parser6(rem5, out var r6, out var rem6))
        {
            result = CreateResult(
                selector(r1.Value, r2.Value, r3.Value, r4.Value, r5.Value, r6.Value),
                input,
                rem6);
            remaining = rem6;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    private static Parsed<T> CreateResult<T>(
        T value,
        ReadOnlySpan<Token> input,
        ReadOnlySpan<Token> remaining)
    {
        var span = ConsumedSpan(input, remaining);
        Locate(value, span);
        return new Parsed<T>(value, span);
    }

    private static void Locate<T>(T value, TextSpan span)
    {
        if (value is Node node)
        {
            node.Span = span;
        }
    }

    private static TextSpan ConsumedSpan(
        ReadOnlySpan<Token> input,
        ReadOnlySpan<Token> remaining)
    {
        var consumedLength = input.Length - remaining.Length;
        if (consumedLength == 0)
        {
            return Point(input);
        }

        return new TextSpan(input[0].Span.Start, input[consumedLength - 1].Span.End);
    }

    private static TextSpan Point(ReadOnlySpan<Token> input)
    {
        var index = input.IsEmpty ? 0 : input[0].Span.Start;
        return new TextSpan(index, index);
    }
}
