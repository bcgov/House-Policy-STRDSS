using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Moq;
using StrDss.Common;
using StrDss.Data.Repositories;
using StrDss.Service;
using StrDss.Service.HttpClients;
using Xunit;

namespace StrDss.Test;

public class PermitValidationServiceShould
{
    [Fact]
    public async Task ReturnTheExistingTextForAnActivePermitAndSendRegistrationHeaders()
    {
        using var context = CreateContext(HttpStatusCode.OK, """
            {"identifier":"R123456","status":"ACTIVE","address":{}}
            """);

        var result = await context.Service.ValidateRegistrationPermitAsync("R123456", "2", "123", "V1A 2B3");

        Assert.True(result.isValid);
        Assert.Equal("200:ACTIVE", result.registrationText);
        Assert.Equal(HttpMethod.Post, context.Handler.Method);
        Assert.Equal("https://registration.test/permits/:validatePermit", context.Handler.RequestUri?.AbsoluteUri);
        Assert.Equal("test-account", Assert.Single(context.Handler.RequestHeaders["Account-Id"]));
        Assert.Equal("test-api-key", Assert.Single(context.Handler.RequestHeaders["x-apikey"]));
        Assert.Contains("application/json", context.Handler.RequestHeaders["Accept"]);

        using var body = JsonDocument.Parse(context.Handler.RequestBody!);
        Assert.Equal("R123456", body.RootElement.GetProperty("identifier").GetString());
        var address = body.RootElement.GetProperty("address");
        Assert.Equal("2", address.GetProperty("unitNumber").GetString());
        Assert.Equal("123", address.GetProperty("streetNumber").GetString());
        Assert.Equal("V1A 2B3", address.GetProperty("postalCode").GetString());
    }

    [Fact]
    public async Task PreserveErrorDetailsForA200ResponseWithoutStatus()
    {
        using var context = CreateContext(HttpStatusCode.OK, """
            {"identifier":"R123456","errors":[{"code":"ADDRESS_MISMATCH","message":"Street differs"}]}
            """);

        var result = await context.Service.ValidateRegistrationPermitAsync("R123456", "", "123", "V1A 2B3");

        Assert.False(result.isValid);
        Assert.Equal("ADDRESS_MISMATCH:Street differs", result.registrationText);
    }

    [Fact]
    public async Task ReturnTheExistingMissingStatusTextWhenA200ResponseHasNoStatusOrErrors()
    {
        using var context = CreateContext(HttpStatusCode.OK, """
            {"identifier":"R123456"}
            """);

        var result = await context.Service.ValidateRegistrationPermitAsync("R123456", "", "123", "V1A 2B3");

        Assert.False(result.isValid);
        Assert.Equal(RegistrationValidationText.StatusNotFound, result.registrationText);
    }

    [Theory]
    [InlineData(400, "{\"rootCause\":\"[message:Missing field, message:Invalid value]\"}", "400:Missing field Invalid value")]
    [InlineData(400, "{\"errors\":[]}", "400:Unknown error.")]
    [InlineData(401, "{}", "401:Unauthorized access.")]
    [InlineData(404, "{}", "404:Permit not found.")]
    [InlineData(500, "{}", "500:Registration validation Api threw an undhandled exception.")]
    public async Task PreserveTheExistingTextForNonSuccessResponses(int statusCode, string content, string expectedText)
    {
        using var context = CreateContext((HttpStatusCode)statusCode, content);

        var result = await context.Service.ValidateRegistrationPermitAsync("R123456", "", "123", "V1A 2B3");

        Assert.False(result.isValid);
        Assert.Equal(expectedText, result.registrationText);
    }

    private static ValidationContext CreateContext(HttpStatusCode statusCode, string responseContent)
    {
        var handler = new RecordingHttpMessageHandler(statusCode, responseContent);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["REGISTRATION_API_URL"] = "https://registration.test/",
                ["REGISTRATION_API_KEY"] = "test-api-key",
                ["REGISTRATION_API_ACCOUNT"] = "test-account"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHttpMessageHandlerBuilderFilter>(new StubHttpMessageHandlerBuilderFilter(handler));
        services.AddHttpClients(configuration);
        var provider = services.BuildServiceProvider();
        var service = new PermitValidationService(
            provider.GetRequiredService<IRegistrationApiClient>(),
            Mock.Of<IGeocoderService>(),
            Mock.Of<IOrganizationRepository>(),
            configuration,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<StrDssLogger>>());

        return new ValidationContext(service, handler, provider);
    }

    private sealed class ValidationContext(
        PermitValidationService service,
        RecordingHttpMessageHandler handler,
        ServiceProvider provider) : IDisposable
    {
        public PermitValidationService Service { get; } = service;

        public RecordingHttpMessageHandler Handler { get; } = handler;

        public void Dispose() => provider.Dispose();
    }

    private sealed class StubHttpMessageHandlerBuilderFilter(HttpMessageHandler handler) : IHttpMessageHandlerBuilderFilter
    {
        public Action<HttpMessageHandlerBuilder> Configure(Action<HttpMessageHandlerBuilder> next) => builder =>
        {
            next(builder);
            builder.PrimaryHandler = handler;
        };
    }

    private sealed class RecordingHttpMessageHandler(HttpStatusCode statusCode, string responseContent) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }

        public Uri? RequestUri { get; private set; }

        public Dictionary<string, string[]> RequestHeaders { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            RequestHeaders = request.Headers.ToDictionary(
                header => header.Key,
                header => header.Value.ToArray(),
                StringComparer.OrdinalIgnoreCase);
            RequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode)
            {
                RequestMessage = request,
                Content = new StringContent(responseContent, Encoding.UTF8, "application/json")
            };
        }
    }
}
