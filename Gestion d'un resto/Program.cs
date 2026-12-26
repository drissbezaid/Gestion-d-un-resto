using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Base de données SQL Server (chaîne de connexion dans appsettings.json)
builder.Services.AddDbContext<RestaurantContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("RestaurantContext")));

// Carte de fidélité (réglages dans appsettings.json, section « Fidelite »)
builder.Services.Configure<FideliteOptions>(builder.Configuration.GetSection("Fidelite"));
builder.Services.AddScoped<FideliteService>();

// Vérification en deux étapes : code envoyé par email (Gmail SMTP)
builder.Services.AddMemoryCache();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<CodeVerificationService>();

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

        // EnsureCreated ne modifie pas une base existante : on ajoute ici les tables et colonnes
        // apparues après sa création (sinon « Invalid column name »). Une instruction par lot SQL.
        string[] miseAJour =
        {
            "IF COL_LENGTH('Ingredients', 'PrixSupplement') IS NULL ALTER TABLE Ingredients ADD PrixSupplement decimal(10,2) NULL;",
            "IF COL_LENGTH('Ingredients', 'QuantiteSupplement') IS NULL ALTER TABLE Ingredients ADD QuantiteSupplement decimal(12,3) NULL;",
            "IF COL_LENGTH('Plats', 'ImageUrl') IS NULL ALTER TABLE Plats ADD ImageUrl nvarchar(500) NULL;",
            @"IF OBJECT_ID('Coupons') IS NULL CREATE TABLE Coupons (
                Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Coupons PRIMARY KEY,
                Code nvarchar(20) NOT NULL,
                Type int NOT NULL,
                Valeur decimal(10,2) NOT NULL,
                DateCreation datetime2 NOT NULL,
                DateExpiration datetime2 NOT NULL,
                Origine int NOT NULL,
                ClientId int NULL CONSTRAINT FK_Coupons_Clients_ClientId REFERENCES Clients (Id));",
            "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Coupons_Code') CREATE UNIQUE INDEX IX_Coupons_Code ON Coupons (Code);",
            "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Coupons_ClientId') CREATE INDEX IX_Coupons_ClientId ON Coupons (ClientId);",
            "IF COL_LENGTH('Ventes', 'RemiseCoupon') IS NULL ALTER TABLE Ventes ADD RemiseCoupon decimal(12,2) NOT NULL CONSTRAINT DF_Ventes_RemiseCoupon DEFAULT 0;",
            "IF COL_LENGTH('Ventes', 'CouponId') IS NULL ALTER TABLE Ventes ADD CouponId int NULL CONSTRAINT FK_Ventes_Coupons_CouponId REFERENCES Coupons (Id);",
            "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Ventes_CouponId') EXEC('CREATE UNIQUE INDEX IX_Ventes_CouponId ON Ventes (CouponId) WHERE CouponId IS NOT NULL');"
        };
        foreach (var sql in miseAJour)
            db.Database.ExecuteSqlRaw(sql);
    }
    await DbSeeder.SeedAsync(db, hasher, app.Configuration["ComptesDemo:Email"]);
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
