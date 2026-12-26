using ServiceLib.ViewModels;

namespace ServiceLib.Tests.Services;

public class SpeedtestDataTests
{
    [Test]
    public async Task MeasureSpeed_StopsAtTheLimitOfALargeFile()
    {
        var source = new EndlessStream();
        using var client = new HttpClient(new StreamHandler(source));

        var speed = await SpeedtestService.MeasureSpeedAsync(client, "http://localhost/50mb.test", 100_000, CancellationToken.None);

        await (speed > 0).Should().BeTrue();
        await source.Total.Should().BeEqualTo(100_000L);
    }

    [Test]
    public async Task SpeedTestCost_CountsEveryServer()
    {
        await ProfilesViewModel.DescribeSpeedTestCost(654).Should().BeEqualTo(string.Format(ResUI.GbSpeedTestCost, 654, 654));
    }

    private sealed class StreamHandler(Stream stream) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) });
        }
    }

    private sealed class EndlessStream : Stream
    {
        public long Total { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => Total; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Total += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Total += buffer.Length;
            return ValueTask.FromResult(buffer.Length);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
