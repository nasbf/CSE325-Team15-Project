using Recipefy.Components;
using Recipefy.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;


var builder = WebApplication.CreateBuilder(args);

// register the database

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Recipe pages run in long-lived interactive circuits, so they get a short-lived DbContext per operation from this factory.
builder.Services.AddDbContextFactory<ApplicationDbContext>(
    options => options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")),
    ServiceLifetime.Scoped);
builder.Services.AddScoped<RecipeService>();
builder.Services.AddScoped<ShoppingListService>();
builder.Services.AddScoped<MealPlanService>();


builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        // Sign-in looks users up by email, so two accounts must never share one.
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/sign-in"; 
    options.AccessDeniedPath = "/sign-in";
});
builder.Services.AddAuthorization();
// Add services to the container.
builder.Services.AddCascadingAuthenticationState();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Opt-in (used by the end-to-end tests): create/upgrade the SQLite database on startup.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await DatabaseInitializer.InitializeAsync(
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
}

// Opt-in (on in Development): fill an empty database with demo cooks and recipes.
if (app.Configuration.GetValue<bool>("Database:Seed"))
{
    using var scope = app.Services.CreateScope();
    await SeedData.InitializeAsync(scope.ServiceProvider);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Binding the posted form makes ASP.NET Core require an antiforgery token, so other sites can't sign users out.
app.MapPost("/sign-out", async (SignInManager<IdentityUser> signInManager, IFormCollection form) =>
{
    await signInManager.SignOutAsync();
    return Results.LocalRedirect("/");
}).RequireAuthorization();

app.Run();
