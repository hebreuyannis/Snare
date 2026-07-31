using Serilog;
using Snare.Proxy;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    builder.Services.Configure<ProxyOptions>(builder.Configuration.GetSection("Proxy"));
    builder.Services.AddHostedService<ProxyBackgroundService>();

    var app = builder.Build();

    app.UseSerilogRequestLogging();
    app.UseDefaultFiles(); 
    app.UseStaticFiles();    

    app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

    app.Run();
} catch( Exception ex) { Log.Fatal(ex, "Snare was suddenly terminated"); }
finally { Log.CloseAndFlush(); }
