extern alias AzureIdentitySdk;

using EduHub.Services;
using EduHub.Services.Abstractions;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<EduHub.Web.Infrastructure.CourseThumbnailStore>();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddEduHubServices(builder.Configuration);
builder.Services.AddScoped<EduHub.Services.Media.LocalLessonMedia>();
builder.Services.AddSingleton<MediaAuthoring>();
builder.Services.AddSingleton<Azure.Core.TokenCredential>(_ => new AzureIdentitySdk::Azure.Identity.ManagedIdentityCredential());

builder.Services.AddControllersWithViews(o =>
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await app.Services.InitializeEduHubAsync();

app.Run();

// Make Program accessible to tests
public partial class Program { }
