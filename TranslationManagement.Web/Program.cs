using TranslationManagement.Web;
using TranslationManagement.Web.Components;

var builder = WebApplication.CreateBuilder(args);

var apiBaseAddress = builder.Configuration["Api:BaseAddress"]
    ?? throw new InvalidOperationException("Api:BaseAddress must be configured.");
var apiBaseUri = new Uri(apiBaseAddress, UriKind.Absolute);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient<TranslationManagementClient>(client => client.BaseAddress = apiBaseUri);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
