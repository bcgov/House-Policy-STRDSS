using System.IO.Compression;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace StrDss.Test;

public class ResponseCompressionShould
{
    private static readonly string Body = $"{{\"value\":\"{new string('a', 4096)}\"}}";

    [Theory]
    [InlineData("gzip", false)]
    [InlineData("br", false)]
    [InlineData("gzip", true)]
    [InlineData("br", true)]
    public async Task CompressNegotiatedJsonWithoutChangingItsContents(string encoding, bool https)
    {
        await using var app = await StartApplication(https);
        using var client = CreateClient(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/json");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));

        using var response = await client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.Equal(encoding, Assert.Single(response.Content.Headers.ContentEncoding));
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        await using var compressed = await response.Content.ReadAsStreamAsync();
        await using Stream decompressed = encoding == "gzip"
            ? new GZipStream(compressed, CompressionMode.Decompress)
            : new BrotliStream(compressed, CompressionMode.Decompress);
        using var reader = new StreamReader(decompressed);
        Assert.Equal(Body, await reader.ReadToEndAsync());
    }

    [Theory]
    [InlineData("/json", false)]
    [InlineData("/binary", true)]
    public async Task LeaveUnsupportedResponsesUncompressed(string path, bool requestGzip)
    {
        await using var app = await StartApplication(https: true);
        using var client = CreateClient(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (requestGzip)
        {
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
        }

        using var response = await client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Equal(Body, await response.Content.ReadAsStringAsync());
    }

    private static async Task<WebApplication> StartApplication(bool https)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddServiceDefaults();
        var app = builder.Build();
        if (https)
        {
            app.Use(async (context, next) =>
            {
                context.Request.Scheme = "https";
                await next(context);
            });
        }

        app.UseResponseCompression();
        app.MapGet("/json", () => Results.Text(Body, "application/json"));
        app.MapGet("/binary", () => Results.Text(Body, "application/octet-stream"));
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        return new HttpClient { BaseAddress = new Uri(Assert.Single(addresses.Addresses)) };
    }
}
