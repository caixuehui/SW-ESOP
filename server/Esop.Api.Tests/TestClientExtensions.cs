using System.Net.Http;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Esop.Api.Tests;

internal static class TestClientExtensions
{
    public static HttpClient CreateAdminClient(this WebApplicationFactory<Program> factory, string adminUser = "unit-test")
    {
        var client = factory.CreateClient();
        return client.WithAdminHeader(adminUser);
    }

    public static HttpClient WithAdminHeader(this HttpClient client, string adminUser = "unit-test")
    {
        if (!client.DefaultRequestHeaders.Contains("X-Admin-User"))
        {
            client.DefaultRequestHeaders.Add("X-Admin-User", adminUser);
        }
        return client;
    }
}
