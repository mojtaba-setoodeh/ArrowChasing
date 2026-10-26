using ArrowChasing.Api.Hubs;
using ArrowChasing.Api.Services;
using ArrowChasing.Core;
using ArrowChasing.Core.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton<IGameEngine, GameEngine>();
builder.Services.AddHostedService<ArrowMovementService>();
builder.Services.AddHostedService<MultiplierUpdateService>();
builder.Services.AddHostedService<BetCleanupService>();

builder.Services.AddSingleton<IArrowPositionGenerator,RandomArrowPositionGenerator>();

builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
	options.AddPolicy("ReactClient", policy =>
	{
		policy.WithOrigins("http://localhost:5173")
			.AllowAnyHeader()
			.AllowAnyMethod()
			.AllowCredentials();
	});
});

builder.Services
	.AddOptions<GameSettings>()
	.Bind(builder.Configuration.GetSection("GameSettings"))
	.Validate(settings => settings.BetExpirationMovements > 0,
		"BetExpirationMovements must be positive.")
	.Validate(settings => settings.SettledBetRetentionMinutes > 0,
		"SettledBetRetentionMinutes must be positive.")
	.ValidateOnStart();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();

	app.UseSwaggerUI(options =>
	{
		options.SwaggerEndpoint(
			"/openapi/v1.json",
			"ArrowChasing API v1");
	});
}

app.UseHttpsRedirection();

app.UseCors("ReactClient");

app.UseAuthorization();

app.MapControllers();

app.MapHub<GameHub>("/gamehub");

app.Run();

public partial class Program;
