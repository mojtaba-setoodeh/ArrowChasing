using ArrowChasing.Core;
using ArrowChasing.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ArrowChasing.Api.Services;

public sealed class BetCleanupService(
	IGameEngine gameEngine,
	ILogger<BetCleanupService> logger,
	IOptions<GameSettings> options)
	: BackgroundService

{
	private readonly GameSettings _settings = options.Value;

	protected override async Task ExecuteAsync(
		CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(
			TimeSpan.FromMinutes(1));

		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			var cutoff =
				DateTimeOffset.UtcNow.AddMinutes(-_settings.SettledBetRetentionMinutes);

			var removed =
				gameEngine.CleanupSettledBets(cutoff);

			logger.LogInformation(
				"Removed {Count} expired bets",
				removed);
		}
	}
}