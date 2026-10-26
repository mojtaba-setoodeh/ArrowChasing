using ArrowChasing.Api.Hubs;
using ArrowChasing.Core;
using Microsoft.AspNetCore.SignalR;

namespace ArrowChasing.Api.Services;

public class MultiplierUpdateService(
	IGameEngine gameEngine,
	IHubContext<GameHub> hubContext,
	ILogger<MultiplierUpdateService> logger)
	: BackgroundService
{
	protected override async Task ExecuteAsync(
		CancellationToken stoppingToken)
	{
		while (!stoppingToken.IsCancellationRequested)
		{
			int delay = Random.Shared.Next(500, 1001);

			await Task.Delay(delay, stoppingToken);

			var blocks = gameEngine.UpdateMultipliers();

			await hubContext.Clients.All.SendAsync(
				"MultipliersUpdated",
				blocks,
				stoppingToken);

			logger.LogInformation(
				"Multipliers updated after {Delay} ms",
				delay);
		}
	}
}