using System;

namespace Matter.Core;

/// <summary>A machine-readable failure. <see cref="Code"/> is stable and testable; <see cref="Message"/> is for humans and logs.</summary>
public readonly record struct OperationError
{
    public OperationError(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
    }

    public string Code { get; }

    public string Message { get; }

    public override string ToString() => $"{Code}: {Message}";
}

/// <summary>Outcome of an operation that returns no value. A default instance is a failure, never a success.</summary>
public readonly struct Result
{
    private readonly OperationError? _error;
    private readonly bool _succeeded;

    private Result(bool succeeded, OperationError? error)
    {
        _succeeded = succeeded;
        _error = error;
    }

    public bool IsSuccess => _succeeded;

    public bool IsFailure => !_succeeded;

    internal static readonly OperationError Uninitialised = new("core.uninitialised_result", "The result was never assigned.");

    /// <summary>The failure. A default (uninitialised) result reports an explicit "uninitialised" error.</summary>
    public OperationError Error => _succeeded ? throw new InvalidOperationException("A successful result has no error.")
        : _error ?? Uninitialised;

    public static Result Success() => new(true, null);

    public static Result Failure(OperationError error) => new(false, error);

    public static Result<T> Success<T>(T value) => new(value);

    public static Result<T> Failure<T>(OperationError error) => new(error);
}

/// <summary>Outcome of an operation that returns a value on success. A default instance is a failure, never a success.</summary>
public readonly struct Result<T>
{
    private readonly T? _value;
    private readonly OperationError? _error;
    private readonly bool _succeeded;

    internal Result(T value)
    {
        _succeeded = true;
        _value = value;
        _error = null;
    }

    internal Result(OperationError error)
    {
        _succeeded = false;
        _value = default;
        _error = error;
    }

    public bool IsSuccess => _succeeded;

    public bool IsFailure => !_succeeded;

    public T Value => _succeeded ? _value! : throw new InvalidOperationException($"Cannot read the value of a failed result: {Error}.");

    public OperationError Error => _succeeded ? throw new InvalidOperationException("A successful result has no error.")
            : _error ?? Result.Uninitialised;

    public bool TryGetValue(out T value)
    {
        value = _succeeded ? _value! : default!;
        return _succeeded;
    }
}
