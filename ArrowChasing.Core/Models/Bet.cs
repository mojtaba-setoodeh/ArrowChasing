namespace ArrowChasing.Core.Models;

public record Bet(
	Guid Id,
	decimal TotalStake,
	long StartMovementNumber,
	long ExpirationMovementNumber,
	IReadOnlyList<BetSelection> Selections)
{
	public DateTimeOffset? SettledAtUtc { get; init; }
}