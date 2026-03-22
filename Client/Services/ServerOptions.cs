using System;

namespace Client.Services;

public sealed class ServerOptions
{
    public const string SectionName = "Server";
    public const string DefaultUrl = "http://localhost:5296";

    public string? Url { get; set; }

    public Uri GetAddressOrDefault()
    {
        var rawUrl = string.IsNullOrWhiteSpace(Url) ? DefaultUrl : Url;
        return new Uri(rawUrl, UriKind.Absolute);
    }
}
