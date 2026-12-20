using FluentValidation;
using GameHub.Infrastructure.Extensions;
using Scalar.AspNetCore;
using Serilog;

// ── Bootstrap logger (antes de todo) ──────────────────────────
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

var builder = WebApplication.CreateBuilder(args);

// ── Serilog ───────────────────────────────────────────────────
builder.Host.UseSerilog((ctx, services, config) =>
{
    config
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .WriteTo.Console(outputTemplate:
            "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
        .WriteTo.File(
            "logs/gamehub-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 5,
            rollOnFileSizeLimit: true);
});

//======================================//
//        INYECCIÓN DE SERVICIOS        //
//======================================//

builder.Services.AddConfiguration(builder.Configuration);
builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddStorage();
builder.Services.AddCache(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.SetupCors(builder.Configuration);
builder.Services.SetupOpenApi();
builder.Services.AddGameConnectionHandlers();
builder.Services.SetupWebSocket(builder.Configuration);

// ── FluentValidation ──────────────────────────────────────────────────────
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddApplicationServices();
builder.Services.AddCliCommands();

//=============================================//
//        FIN DE INYECCIÓN DE SERVICIOS        //
//=============================================//

var app = builder.Build();
await app.MigrateAndSeedAsync();

// ── INTERCEPCIÓN DE COMANDOS CLI ──────────────────────────────
if (await app.HandleCliCommandsAsync(args))
    return;

// ── Middleware ────────────────────────────────────────────────
// La ruta de ingreso contiene la credencial de invitación.
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api/matches/join-by-code"),
    branch => branch.UseSerilogRequestLogging());
app.UseCors("DefaultPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.DisableAgent();
        options.AddPreferredSecuritySchemes("Bearer");
    });
}

app.UseHttpsRedirection();

// ── Endpoints ─────────────────────────────────────────────────
app.MapEndpoints();
app.MapSocketEndpoints();
app.MapGet("/health", () => Results.Ok("healthy")).AllowAnonymous();
app.Run();

// Para WebApplicationFactory<Program> en tests de integración.
public partial class Program { }
