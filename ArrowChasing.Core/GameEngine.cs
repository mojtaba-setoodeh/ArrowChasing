using ArrowChasing.Core.Configuration;
using ArrowChasing.Core.Models;
using Microsoft.Extensions.Options;

namespace ArrowChasing.Core;

public class GameEngine : IGameEngine
{
	public const int GridSize = 25;

	private readonly Lock _sync = new();

	private List<Block> _blocks;

	private int _currentPosition = 12;

	private long _currentMovementNumber;

	private readonly Dictionary<Guid, Bet> _bets = new();

	private readonly IArrowPositionGenerator _positionGenerator;

	private readonly GameSettings _settings;

	public GameEngine(
		IArrowPositionGenerator positionGenerator,
		IOptions<GameSettings> options)
	{
		_positionGenerator = positionGenerator;
		_blocks = Enumerable.Range(0, GridSize)
			.Select(id => new Block(id, GenerateMultiplier()))
			.ToList();
		_settings = options.Value;
	}

	public int CurrentPosition
	{
		get
		{
			lock (_sync)
			{
				return _currentPosition;
			}
		}
	}

	public IReadOnlyList<Block> Blocks
	{
		get
		{
			lock (_sync)
			{
				return _blocks.ToArray();
			}
		}
	}

	public int MoveArrow()
	{
		lock (_sync)
		{
			_currentPosition = _positionGenerator.NextPosition(_blocks.Count);
			_currentMovementNumber++;

			SettleBets();

			return _currentPosition;
		}
	}

	public IReadOnlyList<Block> UpdateMultipliers()
	{
		lock (_sync)
		{
			_blocks = _blocks
				.Select(block => block with
				{
					Multiplier = GenerateMultiplier()
				})
				.ToList();

			return _blocks.ToArray();
		}
	}


	public Bet PlaceBet(
		decimal totalStake,
		IReadOnlyList<int> blockIds)
	{
		if (totalStake <= 0)
		{
			throw new ArgumentException(
				"Total stake must be positive.",
				nameof(totalStake));
		}

		if (blockIds is null || blockIds.Count == 0)
		{
			throw new ArgumentException(
				"At least one block must be selected.",
				nameof(blockIds));
		}

		if (blockIds.Any(id => id < 0 || id >= GridSize))
		{
			throw new ArgumentException(
				"Invalid block ID.",
				nameof(blockIds));
		}

		if (blockIds.Distinct().Count() != blockIds.Count)
		{
			throw new ArgumentException(
				"Duplicate block IDs are not allowed.",
				nameof(blockIds));
		}

		// Require an amount that can be represented in cents.
		if (decimal.Round(totalStake, 2) != totalStake)
		{
			throw new ArgumentException(
				"Stake must have at most two decimal places.",
				nameof(totalStake));
		}

		long totalCents = checked((long)(totalStake * 100));

		if (totalCents < blockIds.Count)
		{
			throw new ArgumentException(
				"Each selected block must receive at least one cent.",
				nameof(totalStake));
		}

		lock (_sync)
		{
			long baseCents = totalCents / blockIds.Count;
			long remainingCents = totalCents % blockIds.Count;

			var selections = CreateBetSelections(
				blockIds,
				baseCents,
				remainingCents);

			var bet = new Bet(
				Id: Guid.NewGuid(),
				TotalStake: totalStake,
				StartMovementNumber: _currentMovementNumber,
				ExpirationMovementNumber: _currentMovementNumber + _settings.BetExpirationMovements,
				Selections: selections);

			_bets.Add(bet.Id, bet);

			return bet;
		}
	}

	private BetSelection[] CreateBetSelections(
		IReadOnlyList<int> blockIds,
		long baseCents,
		long remainingCents)
	{
		return blockIds
			.Select((blockId, index) =>
			{
				long allocatedCents =
					baseCents + (index < remainingCents ? 1 : 0);

				return new BetSelection(
					BlockId: blockId,
					Stake: allocatedCents / 100m,
					LockedMultiplier: _blocks[blockId].Multiplier);
			})
			.ToArray();
	}

	private static decimal GenerateMultiplier()
	{
		return Random.Shared.Next(110, 311) / 100m;
	}

	
	public Bet? GetBet(Guid betId)
	{
		lock (_sync)
		{
			return _bets.GetValueOrDefault(betId);
		}
	}

	private void SettleBets()
	{
		foreach (var (betId, bet) in _bets.ToArray())
		{
			// Skip bets that are already fully settled.
			if (bet.Selections.All(selection =>
				    selection.Status != BetSelectionStatus.Pending))
			{
				continue;
			}

			// A bet is eligible only for movements after confirmation.
			if (_currentMovementNumber <= bet.StartMovementNumber)
			{
				continue;
			}

			var updatedSelections = bet.Selections
				.Select(selection =>
					SettleSelection(
						selection,
						bet.ExpirationMovementNumber))
				.ToArray();

			var isFullySettled = updatedSelections.All(
				selection => selection.Status != BetSelectionStatus.Pending);

			_bets[betId] = bet with
			{
				Selections = updatedSelections,
				SettledAtUtc = isFullySettled
					? DateTimeOffset.UtcNow
					: null
			};
		}
	}

	private BetSelection SettleSelection(
		BetSelection selection,
		long expirationMovementNumber)
	{
		if (selection.Status != BetSelectionStatus.Pending)
		{
			return selection;
		}

		// Winning takes priority, including on movement 10.
		if (selection.BlockId == _currentPosition)
		{
			return selection with
			{
				Status = BetSelectionStatus.Won,
				Payout = decimal.Round(
					selection.Stake * selection.LockedMultiplier,
					2,
					MidpointRounding.AwayFromZero)
			};
		}

		// Unvisited selections lose after movement 10.
		if (_currentMovementNumber >= expirationMovementNumber)
		{
			return selection with
			{
				Status = BetSelectionStatus.Lost,
				Payout = 0m
			};
		}

		return selection;
	}

	public int CleanupSettledBets(
		DateTimeOffset cutoff)
	{
		lock (_sync)
		{
			var expiredIds = _bets
				.Where(pair =>
					pair.Value.SettledAtUtc is { } settledAt &&
					settledAt <= cutoff)
				.Select(pair => pair.Key)
				.ToArray();

			foreach (var id in expiredIds)
			{
				_bets.Remove(id);
			}

			return expiredIds.Length;
		}
	}
}