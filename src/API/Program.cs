using API.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Configuration;
using System.Reflection;
using DataFacade.CommandHandlers.Stories;
using Wolverine;

namespace API;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var configuration = builder.Configuration;

        new string[] {
            "ConnectionStrings:CosmosConnection"
        }.ToList().ForEach(c => HandleMissingConfig(configuration, c));

        // Add services to the container.

        builder.Services.AddControllers(options =>
        {
            options.CacheProfiles.Add("10MinutesPublic",
                new Microsoft.AspNetCore.Mvc.CacheProfile()
                {
                    Duration = 10 * 60,
                    NoStore = false,
                    Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.Any
                });
        });

        // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SupportNonNullableReferenceTypes();
        });

        builder.Services.AddApplicationInsightsTelemetry();

        builder.Services.AddTransient<DataFacade.DataSource.Interfaces.IStoriesDataSource, DataFacade.DataSource.StoriesDataSource>();
        builder.Services.AddSingleton<DataFacade.DB.CosmosDB>((serviceProvider) => new DataFacade.DB.CosmosDB(serviceProvider.GetService<ILogger<DataFacade.DB.CosmosDB>>()!, configuration.GetConnectionString("CosmosConnection")!));

        var MyAllowSpecificOrigins = "_myAllowSpecificOrigins";
        builder.Services.AddCors(options =>
        {
            options.AddPolicy(name: MyAllowSpecificOrigins,
                              policy =>
                              {
                                  policy.WithOrigins("https://www.robertlynja.com",
                                                      "http://localhost:3000")
                                  .AllowAnyMethod()
                                  .AllowAnyHeader();
                              });
        });

        builder.Services.AddOutputCache();

        builder.Host.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.MediatorOnly;
            opts.Discovery.IncludeAssembly(Assembly.Load(nameof(DataFacade)));
        }).StartAsync();

        builder.Services.Configure<Data.Configuration.ConnectionStringsOptions>(
            builder.Configuration.GetSection(Data.Configuration.ConnectionStringsOptions.Position));

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment() || app.Environment.IsStaging() || app.Environment.IsEnvironment("Local"))
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseRouting();

        app.UseCors(MyAllowSpecificOrigins);

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.UseOutputCache();
        app.MapControllers();

        app.Run();
    }

    private static void HandleMissingConfig(Microsoft.Extensions.Configuration.ConfigurationManager configuration, string key)
    {
        if (string.IsNullOrWhiteSpace(configuration[key]))
        {
            throw new ConfigurationErrorsException($"{key} configuration is not set");
        }
    }
}