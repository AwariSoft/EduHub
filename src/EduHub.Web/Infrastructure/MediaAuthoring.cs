namespace EduHub.Web.Infrastructure;

public sealed class MediaAuthoring(IConfiguration configuration, IWebHostEnvironment environment)
{
    public bool Enabled => configuration.GetValue<bool?>("Media:AuthoringEnabled") ?? environment.IsDevelopment();
}
