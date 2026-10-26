using ArrowChasing.Api.Hubs;
using ArrowChasing.Core;
using Microsoft.AspNetCore.SignalR;

namespace ArrowChasing.Api.Services;

public class ArrowMovementService(
	IGameEngine gameEngine,
	IHubContext<GameHub> hubContext,
	ILogger<ArrowMovementService> logger)
	: BackgroundService
{
	protected override async Task ExecuteAsync(
		CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(
			TimeSpan.FromSeconds(1));

		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			int position = gameEngine.MoveArrow();

			await hubContext.Clients.All.SendAsync(
				"ArrowMoved",
				position,
				stoppingToken);

			logger.LogInformation(
				"Arrow moved to block {Position}",
				position);
		}
	}
}