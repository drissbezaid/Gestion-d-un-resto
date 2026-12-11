using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Base de données SQL Server (chaîne de connexion dans appsettings.json)
builder.Services.AddDbContext<RestaurantContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RestaurantContext")));

// Hachage des mots de passe des employés
builder.Services.AddScoped<IPasswordHasher<Employe>, PasswordHasher<Employe>>();

// Authentification par cookie + rôles
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccesRefuse";
        options.ExpireTimeSpan = TimeSpan.FromHours(10);
    });
builder.Services.AddAuthorization();

// Culture française, mais avec le point comme séparateur décimal
// (les champs <input type="number"> envoient toujours "12.5").
var culture = new CultureInfo("fr-FR");
culture.NumberFormat.NumberDecimalSeparator = ".";
culture.NumberFormat.CurrencyDecimalSeparator = ".";
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var app = builder.Build();

// Création / mise à jour de la base + données de départ
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RestaurantContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Employe>>();
    // S'il existe des migrations (Add-Migration), on les applique.
    // Sinon, la base est créée directement à partir des modèles : pas besoin de la console.
    if (db.Database.GetMigrations().Any())
        db.Database.Migrate();
    else
    {
        db.Database.EnsureCreated();

        // EnsureCreated ne modifie pas une base existante : on ajoute ici les colonnes
        // apparues après sa création (sinon « Invalid column name »).
        db.Database.ExecuteSqlRaw(@"
            IF COL_LENGTH('Ingredients', 'PrixSupplement') IS NULL
                ALTER TABLE Ingredients ADD PrixSupplement decimal(10,2) NULL;
            IF COL_LENGTH('Ingredients', 'QuantiteSupplement') IS NULL
                ALTER TABLE Ingredients ADD QuantiteSupplement decimal(12,3) NULL;");
    }
    await DbSeeder.SeedAsync(db, hasher);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = new List<CultureInfo> { culture },
    SupportedUICultures = new List<CultureInfo> { culture },
    RequestCultureProviders = new List<IRequestCultureProvider>()
});

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
