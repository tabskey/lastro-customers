using Customers.Api.Domain;
using Customers.Api.Features.RegisterCustomer;
using Customers.Api.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, config) => config
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddDbContext<CustomersDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Customers"))
        // SQL Server unique-violation messages carry the key value (the CPF), so keep them out of Error logs.
        .ConfigureWarnings(w => w.Log(
            (CoreEventId.SaveChangesFailed, LogLevel.Debug), (RelationalEventId.CommandError, LogLevel.Debug))));

builder.Services.AddHealthChecks().AddDbContextCheck<CustomersDbContext>();

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<Customer>, PasswordHasher<Customer>>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<RegisterCustomerHandler>();

var app = builder.Build();

app.UseExceptionHandler();

app.MapHealthChecks("/health");
app.MapRegisterCustomer();

app.Run();
