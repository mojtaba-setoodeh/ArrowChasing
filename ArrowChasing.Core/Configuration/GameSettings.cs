namespace ArrowChasing.Core.Configuration;

public sealed class GameSettings
{
	public int BetExpirationMovements { get; set; } = 10;

	public int SettledBetRetentionMinutes { get; set; } = 5;
}