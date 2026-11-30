using System;
using System.Diagnostics.CodeAnalysis;

namespace fuge.Parsing;



public struct Unit();

public delegate bool TryParse<T>(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out T result, out ReadOnlySpan<Token> remaining);

public static class Parser
{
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


    public static TryParse<Unit> Keyword(string ident, StringComparison comparison = StringComparison.Ordinal) => Expect(TokenClass.IDENT).Satisfy(t => t.Equals(ident, comparison)).Select(_ => new Unit());

    public static TryParse<Unit> Punct(string punct) => Expect(TokenClass.PUNCT).Satisfy(t => t.Equals(punct)).Select(_ => new Unit());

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
                list.Add(r);
                currentInput = rem;
            }
            result = list;
            remaining = currentInput;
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
           remaining = rem2;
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
            remaining = rem2;
            return true;
        }
        result = default;
        remaining = input;
        return false;
    };
}
