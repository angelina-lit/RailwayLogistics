using System;

namespace Server.Application.Common;

public readonly struct Result<T>
{
    private Result(T value)
    {
        Value = value;
        Error = null;
        IsSuccess = true;
    }

    private Result(ApplicationError error)
    {
        Error = error ?? throw new ArgumentNullException(nameof(error));
        Value = default!;
        IsSuccess = false;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public T Value { get; }

    public ApplicationError? Error { get; }

    public static Result<T> Success(T value) => new(value);

    public static Result<T> Failure(ApplicationError error) => new(error);

    public T GetValueOrThrow()
    {
        if (IsFailure)
        {
            throw new InvalidOperationException("Cannot access the value of a failed result.");
        }

        return Value;
    }
}
