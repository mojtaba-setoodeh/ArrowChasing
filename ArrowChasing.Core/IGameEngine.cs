using ArrowChasing.Core.Models;

namespace ArrowChasing.Core;

public interface IGameEngine
{
	int CurrentPosition { get; }

	IReadOnlyList<Block> Blocks { get; }

	int MoveArrow();

	IReadOnlyList<Block> UpdateMultipliers();

	Bet PlaceBet(decimal totalStake, IReadOnlyList<int> blockIds);

	Bet? GetBet(Guid betId);

	public int CleanupSettledBets(DateTimeOffset cutoff);
}