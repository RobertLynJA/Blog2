using System.Net;
using System.Net.Http.Json;
using API;
using API.Models.Stories;
using DataFacade.Commands.Stories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Wolverine;

namespace Api.Tests.Http;

public class AnonymousEndpointsTests(ApiTestApplicationFactory factory) : IClassFixture<ApiTestApplicationFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Root_ReturnsHelloMessage()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Hello, I'm working :)", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/testuser")]
    [InlineData("/testadmin")]
    public async Task RemovedTestRoutes_ReturnNotFound(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Stories_ReturnsAnonymousResultsFromMediator()
    {
        var stories = new List<DataFacade.Models.Stories.Story>
        {
            new() { Id = "1", Title = "Title 1", Content = "Content 1", PublishedDate = new DateTime(2024, 1, 2) }
        } as IReadOnlyList<DataFacade.Models.Stories.Story>;

        factory.MessageBus
            .InvokeAsync<IReadOnlyList<DataFacade.Models.Stories.Story>>(Arg.Any<GetStoriesByDateCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(stories));

        var response = await _client.GetAsync("/api/stories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<List<Story>>();
        Assert.NotNull(result);
        Assert.Collection(result,
            story =>
            {
                Assert.Equal("1", story.Id);
                Assert.Equal("Title 1", story.Title);
            });
        await factory.MessageBus.Received(1)
            .InvokeAsync<IReadOnlyList<DataFacade.Models.Stories.Story>>(Arg.Any<GetStoriesByDateCommand>(), Arg.Any<CancellationToken>());
    }
}

public class ApiTestApplicationFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _originalEnvironmentVariables = new();

    public IMessageBus MessageBus { get; } = Substitute.For<IMessageBus>();

    public ApiTestApplicationFactory()
    {
        SetEnvironmentVariable("ConnectionStrings__CosmosConnection", "AccountEndpoint=https://localhost:8081/;AccountKey=test-key;");
        SetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING", "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://localhost:8082/");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IMessageBus>();
            services.AddSingleton(MessageBus);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var (key, value) in _originalEnvironmentVariables)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }

        base.Dispose(disposing);
    }

    private void SetEnvironmentVariable(string key, string value)
    {
        _originalEnvironmentVariables[key] = Environment.GetEnvironmentVariable(key);
        Environment.SetEnvironmentVariable(key, value);
    }
}