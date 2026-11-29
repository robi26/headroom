using System.Net;
using Headroom.Web.Experiments;

namespace Headroom.Web.Tests;

public class HttpExperimentCatalogTests
{
    [Fact]
    public async Task A_failed_load_is_tried_again_on_the_next_call()
    {
        var handler = new FlakyHandler(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "experiments.json")));
        var catalog = new HttpExperimentCatalog(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

        await Assert.ThrowsAsync<HttpRequestException>(catalog.GetAllAsync);
        var experiments = await catalog.GetAllAsync();
        await catalog.GetAllAsync();

        Assert.NotEmpty(experiments);
        Assert.Equal(2, handler.Requests);
    }

    private sealed class FlakyHandler(string json) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(Requests == 1
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
