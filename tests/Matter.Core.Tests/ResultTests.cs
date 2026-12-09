using System;
using Matter.Core;
using Xunit;

namespace Matter.Core.Tests;

public class ResultTests
{
    private static readonly OperationError Sample = new("test.failed", "it failed");

    [Fact]
    public void DefaultResult_IsFailure_NotSuccess()
    {
        Result r = default;
        Assert.True(r.IsFailure);
        Assert.Equal("core.uninitialised_result", r.Error.Code);
    }

    [Fact]
    public void DefaultTypedResult_IsFailure_AndValueThrows()
    {
        Result<int> r = default;
        Assert.False(r.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => r.Value);
    }

    [Fact]
    public void Success_HasNoError()
    {
        var r = Result.Success();
        Assert.True(r.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => r.Error);
    }

    [Fact]
    public void TypedSuccess_ExposesValue()
    {
        var r = Result.Success(42);
        Assert.True(r.IsSuccess);
        Assert.Equal(42, r.Value);
        Assert.True(r.TryGetValue(out var v));
        Assert.Equal(42, v);
    }

    [Fact]
    public void TypedFailure_ExposesErrorAndRefusesValue()
    {
        var r = Result.Failure<string>(Sample);
        Assert.True(r.IsFailure);
        Assert.Equal(Sample, r.Error);
        Assert.False(r.TryGetValue(out _));
        Assert.Throws<InvalidOperationException>(() => r.Value);
    }

    [Fact]
    public void Failure_ExposesError()
    {
        var r = Result.Failure(Sample);
        Assert.True(r.IsFailure);
        Assert.Equal("test.failed", r.Error.Code);
    }

    [Theory]
    [InlineData(null, "m")]
    [InlineData("", "m")]
    [InlineData(" ", "m")]
    [InlineData("c", null)]
    [InlineData("c", "")]
    public void Error_RequiresCodeAndMessage(string? code, string? message) =>
        Assert.ThrowsAny<ArgumentException>(() => new OperationError(code!, message!));

    [Fact]
    public void DefaultError_IsNotUsableAsRealError() =>
        Assert.Null(default(OperationError).Code);
}
