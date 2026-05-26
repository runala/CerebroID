using Cerebroid.Api.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Cerebroid.Api.OpenApi;

public static class SwaggerConfiguration
{
    public const string ApiKeySchemeId = "ApiKey";

    public static IServiceCollection AddCerebroidSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerGenOptions>();
        return services;
    }

    public static WebApplication UseCerebroidSwagger(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Cerebroid API v1");
            options.RoutePrefix = "swagger";
        });

        return app;
    }

    private sealed class ConfigureSwaggerGenOptions(IOptions<ApiKeyOptions> apiKeyOptions)
        : IConfigureOptions<SwaggerGenOptions>
    {
        public void Configure(SwaggerGenOptions options)
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Cerebroid API",
                Version = "v1",
                Description = "Manage Entra ID group membership for app-role–scoped groups."
            });

            var headerName = apiKeyOptions.Value.HeaderName;
            var apiKeyScheme = new OpenApiSecurityScheme
            {
                Name = headerName,
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Description = "API key (Auth:ApiKey). Also accepted as Authorization: Bearer <key>."
            };
            options.AddSecurityDefinition(ApiKeySchemeId, apiKeyScheme);
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(ApiKeySchemeId, document)] = []
            });
        }
    }
}
