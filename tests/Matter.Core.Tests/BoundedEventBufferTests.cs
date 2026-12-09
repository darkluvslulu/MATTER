using System;
using System.Threading.Tasks;
using Matter.Core;
using Xunit;

namespace Matter.Core.Tests;

public class BoundedEventBufferTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_RejectsNonPositiveCapacity(int capacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedEventBuffer<int>(capacity));

    [Fact]
    public void Enqueue_PreservesFifoOrder()
    {
        var q = new BoundedEventBuffer<int>(3);
        Assert.True(q.TryEnqueue(1));
        Assert.True(q.TryEnqueue(2));
        Assert.True(q.TryDequeue(out var a));
        Assert.True(q.TryDequeue(out var b));
        Assert.Equal((1, 2), (a, b));
    }

    [Fact]
    public void Enqueue_WhenFull_RejectsAndCountsDrop()
    {
        var q = new BoundedEventBuffer<int>(2);
        Assert.True(q.TryEnqueue(1));
        Assert.True(q.TryEnqueue(2));
        Assert.False(q.TryEnqueue(3));
        Assert.False(q.TryEnqueue(4));
        Assert.Equal(2, q.Count);
        Assert.Equal(2, q.DroppedCount);
        Assert.Equal(2, q.HighWaterMark);
    }

    [Fact]
    public void Dequeue_WhenEmpty_ReturnsFalse()
    {
        var q = new BoundedEventBuffer<string>(1);
        Assert.False(q.TryDequeue(out _));
        Assert.Equal(0, q.DroppedCount);
    }

    [Fact]
    public async Task ConcurrentProducers_NeverExceedCapacity_AndAccountForEveryItem()
    {
        const int producers = 8, perProducer = 5000, capacity = 100;
        var q = new BoundedEventBuffer<int>(capacity);
        var tasks = new Task[producers];
        for (var p = 0; p < producers; p++)
        {
            tasks[p] = Task.Run(() =>
            {
                for (var i = 0; i < perProducer; i++)
                {
                    q.TryEnqueue(i);
                }
            }, TestContext.Current.CancellationToken);
        }

        await Task.WhenAll(tasks);
        Assert.Equal(capacity, q.Count);
        Assert.Equal((long)producers * perProducer - capacity, q.DroppedCount);
    }
}
