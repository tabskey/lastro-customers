using Customers.Api.Infrastructure;

using Microsoft.EntityFrameworkCore;

using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, config) => config
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddDbContext<CustomersDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Customers")));

builder.Services.AddHealthChecks().AddDbContextCheck<CustomersDbContext>();

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
