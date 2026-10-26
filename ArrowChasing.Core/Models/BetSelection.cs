namespace ArrowChasing.Core.Models;

public record BetSelection(
	int BlockId,
	decimal Stake,
	decimal LockedMultiplier,
	BetSelectionStatus Status = BetSelectionStatus.Pending,
	decimal Payout = 0m);