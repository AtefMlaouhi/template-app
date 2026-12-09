namespace Egma.Technical.Extensions.Pages;

public class WelcomePageOptions
{
    public string Path { get; set; } = "/";
    public string Title { get; set; }
    public string ServiceName { get; set; }
    public bool HasApiDescription { get; set; }

    public static readonly PartialPageOptions SwaggerOptions = new() { Path = "swagger", Description = "API Documentation(Swagger)" };
    public static readonly PartialPageOptions HangfireOptions = new() { Path = "hangfire", Description = "Background Jobs (Hangfire)" };

    public PartialPageOptions JobsOptions { get; set; }
    public PartialPageOptions HealthinessOptions { get; set; }
    public PartialPageOptions HealthinessDetailsOptions { get; set; }

}

public class PartialPageOptions
{
    public string Path { get; set; }
    public string Description { get; set; }
}
