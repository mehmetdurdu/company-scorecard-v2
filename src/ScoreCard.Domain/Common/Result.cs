namespace ScoreCard.Domain.Common;

/// <summary>Lets generic code (pipeline behaviors) build a failed result of any result type.</summary>
public interface IFailable<out TSelf>
{
    static abstract TSelf Fail(Error error);
}

public sealed class Result<T> : IFailable<Result<T>>
{
    private readonly T? _value;

    private Result(T? value, Error? error)
    {
        _value = value;
        Error = error;
    }

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failed result has no value.");

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Fail(Error error) => new(default, error);

#pragma warning disable CA2225 // implicit conversions are the ergonomic path; named factories exist
    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Fail(error);
#pragma warning restore CA2225
}
