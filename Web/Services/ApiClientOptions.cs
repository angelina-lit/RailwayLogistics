namespace RailwayLogistics.Web.Services;

public class ApiClientOptions
{
    public const string SectionName = "ApiClient";
    
    public string BaseUrl { get; set; } = "http://localhost:8080";
    public int TimeoutSeconds { get; set; } = 30;
}
