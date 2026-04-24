using Microsoft.AspNetCore.Http.Timeouts;
using Yt2All.Api;
using Yt2All.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRequestTimeouts();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(_ =>
{
    var ctx = _.GetRequiredService<IHttpContextAccessor>().HttpContext
        ?? throw new InvalidOperationException("HttpContext is not available.");
    var baseUri = $"{ctx.Request.Scheme}://{ctx.Request.Host}{ctx.Request.PathBase}";
    return new HttpClient { BaseAddress = new Uri(baseUri) };
});
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseRequestTimeouts();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapYouTubeDownloadApi();

app.Run();
