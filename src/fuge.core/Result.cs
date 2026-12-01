namespace fuge;

public sealed record Success<T>(T Value);

public sealed record Failure<T>(T Value);

public union Result<TSuccess, TFailure>(Success<TSuccess>, Failure<TFailure>);
