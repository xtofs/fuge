namespace fuge.Parsing;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

public delegate bool TryParse<T>(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out T result, out ReadOnlySpan<Token> remaining);

public static class Parser
{
    public static TryParse<T> Lazy<T>(Func<TryParse<T>> parserFactory)
        => (input, [MaybeNullWhen(false)] out result, out remaining) =>
            parserFactory()(input, out result, out remaining);

    public static TryParse<string> Expect(TokenClass expected) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (!input.IsEmpty && input[0].Class == expected)
        {
            result = input[0].Value;
            remaining = input[1..];
            return true;
        }
        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<string> Expect(params TokenClass[] expected)
        => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (!input.IsEmpty && expected.Contains(input[0].Class))
        {
            result = input[0].Value;
            remaining = input[1..];
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<T> Satisfy<T>(this TryParse<T> parser, Func<T, bool> predicate) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser(input, out var r, out var rem) && predicate(r))
        {
            result = r;
            remaining = rem;
            return true;
        }
        result = default;
        remaining = input;
        return false;
    };


    public static TryParse<Unit> Keyword(string ident, StringComparison comparison = StringComparison.Ordinal)
        => Expect(TokenClass.IDENT, TokenClass.QNAME).Satisfy(t => t.Equals(ident, comparison)).Select(_ => new Unit());

    public static TryParse<Unit> Punct(string punct) => Expect(TokenClass.PUNCT).Satisfy(t => t.Equals(punct)).Select(_ => new Unit());

    public static TryParse<string> Spelling(string spelling, StringComparison comparison = StringComparison.Ordinal)
        => Expect(TokenClass.IDENT, TokenClass.QNAME).Satisfy(t => t.Equals(spelling, comparison));

    public static TryParse<long> Integer => (input, out result, out remaining) =>
    {
        if (Expect(TokenClass.INT)(input, out var value, out var afterValue) && TryParseInteger(value, out result))
        {
            remaining = afterValue;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<double> FloatingPoint => (input, out result, out remaining) =>
    {
        if (Expect(TokenClass.FLOAT)(input, out var value, out var afterValue)
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
        {
            remaining = afterValue;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<Unit> EndOfInput => (input, out result, out remaining) =>
    {
        result = default;
        remaining = input;
        return input.IsEmpty;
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

    public static TryParse<T?> Maybe<T>(this TryParse<T> parser) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser(input, out var r, out var rem))
        {
            result = r;
            remaining = rem;
            return true;
        }
        result = default;
        remaining = input;
        return true;
    };

    public static TryParse<R> Select<T, R>(this TryParse<T> parser, Func<T, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser(input, out var r, out var rem))
        {
            result = selector(r);
            remaining = rem;
            return true;
        }
        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<R> Cast<T, R>(this TryParse<T> parser) where T : R => Select(parser, r => (R)r);


    public static TryParse<IReadOnlyList<T>> Many<T>(this TryParse<T> parser) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
        {
            var list = new List<T>();
            var currentInput = input;
            while (parser(currentInput, out var r, out var rem))
            {
                if (rem.Length >= currentInput.Length)
                {
                    break;
                }

                list.Add(r);
                currentInput = rem;
            }
            result = list;
            remaining = currentInput;
            return true;
        };

    public static TryParse<IReadOnlyList<T>> AtLeastOne<T>(this TryParse<T> parser) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (Seq(parser, parser.Many(), (first, rest) => (IReadOnlyList<T>)new[] { first }.Concat(rest).ToArray())(
            input, out var values, out remaining))
        {
            result = values;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<IReadOnlyList<T>> Separated<T>(this TryParse<T> parser, TryParse<Unit> separator)
        => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (!parser(input, out var first, out var rest))
        {
            result = default;
            remaining = input;
            return false;
        }

        var values = new List<T> { first };
        var current = rest;
        while (Seq(separator, parser, (_, value) => value)(current, out var value, out var next))
        {
            values.Add(value);
            current = next;
        }

        result = values;
        remaining = current;
        return true;
    };


    public static TryParse<T> Never<T>(string message) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<Token> AnyOf(params Token[] expectedTokens) => (input, out result, out remaining) =>
    {
        if (!input.IsEmpty)
        {
            foreach (var expected in expectedTokens)
            {
                if (input[0] == expected)
                {
                    result = input[0];
                    remaining = input[1..];
                    return true;
                }
            }
        }
        result = default;
        remaining = input;
        return false;
    };

    public static TryParse<T> Alt<T>(params TryParse<T>[] parsers) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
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



    public static TryParse<T> InParenthesis<T>(TryParse<Unit> open, TryParse<T> parser, TryParse<Unit> close) => Seq(open, parser, close, (o, p, c) => p);

    public static TryParse<R> Seq<S, T, R>(TryParse<S> parser1, TryParse<T> parser2, Func<S, T, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1) && parser2(rem1, out var r2, out var rem2))
        {
            result = selector(r1, r2);
            remaining = rem2;
            return true;
        }
        result = default;
        remaining = input;
        return false;
    };
    public static TryParse<R> Seq<S, T, U, R>(TryParse<S> parser1, TryParse<T> parser2, TryParse<U> parser3, Func<S, T, U, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
   {
       if (parser1(input, out var r1, out var rem1) && parser2(rem1, out var r2, out var rem2) && parser3(rem2, out var r3, out var rem3))
       {
           result = selector(r1, r2, r3);
           remaining = rem3;
           return true;
       }
       result = default;
       remaining = input;
       return false;
   };

    public static TryParse<R> Seq<S, T, U, V, R>(TryParse<S> parser1, TryParse<T> parser2, TryParse<U> parser3, TryParse<V> parser4, Func<S, T, U, V, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1) && parser2(rem1, out var r2, out var rem2) && parser3(rem2, out var r3, out var rem3) && parser4(rem3, out var r4, out var rem4))
        {
            result = selector(r1, r2, r3, r4);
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
        Func<S, T, U, V, W, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3)
            && parser4(rem3, out var r4, out var rem4)
            && parser5(rem4, out var r5, out var rem5))
        {
            result = selector(r1, r2, r3, r4, r5);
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
        Func<S, T, U, V, W, X, R> selector) => (input, [MaybeNullWhen(false)] out result, out remaining) =>
    {
        if (parser1(input, out var r1, out var rem1)
            && parser2(rem1, out var r2, out var rem2)
            && parser3(rem2, out var r3, out var rem3)
            && parser4(rem3, out var r4, out var rem4)
            && parser5(rem4, out var r5, out var rem5)
            && parser6(rem5, out var r6, out var rem6))
        {
            result = selector(r1, r2, r3, r4, r5, r6);
            remaining = rem6;
            return true;
        }

        result = default;
        remaining = input;
        return false;
    };
}
