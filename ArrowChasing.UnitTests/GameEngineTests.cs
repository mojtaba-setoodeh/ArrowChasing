using ArrowChasing.Core;
using ArrowChasing.Core.Configuration;
using ArrowChasing.Core.Models;
using Microsoft.Extensions.Options;

namespace ArrowChasing.UnitTests;

[TestFixture]
public class GameEngineTests
{
	private FakeArrowPositionGenerator _generator = null!;
	private GameEngine _engine = null!;

	[SetUp]
	public void SetUp()
	{
		var settings = new GameSettings
		{
			BetExpirationMovements = 10,
			SettledBetRetentionMinutes = 5
		};

		_generator = new FakeArrowPositionGenerator();
		_engine = new GameEngine(
			_generator,
			Options.Create(settings));
	}

	[TestCase(0)]
	[TestCase(-1)]
	[TestCase(-100)]
	public void PlaceBet_InvalidStake_Throws(decimal stake)
	{
		Assert.Throws<ArgumentException>(() =>
			_engine.PlaceBet(stake, new[] { 1 }));
	}

	[Test]
	public void PlaceBet_DuplicateBlocks_Throws()
	{
		Assert.Throws<ArgumentException>(() =>
			_engine.PlaceBet(10m, [3, 3]));
	}

	[Test]
	public void PlaceBet_NoSelectedBlocks_Throws()
	{
		Assert.Throws<ArgumentException>(() =>
			_engine.PlaceBet(10m, Array.Empty<int>()));
	}

	[TestCase(-1)]
	[TestCase(25)]
	[TestCase(100)]
	public void PlaceBet_InvalidBlockId_Throws(int blockId)
	{
		Assert.Throws<ArgumentException>(() =>
			_engine.PlaceBet(10m, [blockId]));
	}

	[Test]
	public void PlaceBet_SplitsStakeCorrectly()
	{
		var bet = _engine.PlaceBet(
			10m,
			[1, 2, 3]);

		Assert.Multiple(() =>
		{
			Assert.That(bet.TotalStake, Is.EqualTo(10m));
			Assert.That(bet.Selections, Has.Count.EqualTo(3));

			Assert.That(
				bet.Selections.Sum(s => s.Stake),
				Is.EqualTo(10m));
		});

		// €10 divided into three selections:
		// €3.34 + €3.33 + €3.33.
		Assert.That(
			bet.Selections.Select(s => s.Stake),
			Is.EquivalentTo(
				[3.34m, 3.33m, 3.33m]));
	}

	[Test]
	public void PlaceBet_LessThanOneCentPerBlock_Throws()
	{
		Assert.Throws<ArgumentException>(() =>
			_engine.PlaceBet(
				0.02m,
				[1, 2, 3]));
	}

	[Test]
	public void PlaceBet_InitialSelectionsArePending()
	{
		var bet = _engine.PlaceBet(
			10m,
			[1, 2]);

		Assert.That(
			bet.Selections.All(s => s.Status == BetSelectionStatus.Pending),
			Is.True);
	}

	[Test]
	public void MoveArrow_WhenArrowHitsSelectedBlock_SelectionWins()
	{
		_generator.SetPositions(7);

		var bet = _engine.PlaceBet(
			10m,
			[7]);

		_engine.MoveArrow();

		var updatedBet = _engine.GetBet(bet.Id);
		Assert.That(updatedBet, Is.Not.Null);

		var selection = updatedBet!.Selections.Single();

		Assert.Multiple(() =>
		{
			Assert.That(
				selection.Status,
				Is.EqualTo(BetSelectionStatus.Won));

			Assert.That(
				selection.Payout,
				Is.EqualTo(
					decimal.Round(
						selection.Stake *
						selection.LockedMultiplier,
						2,
						MidpointRounding.AwayFromZero)));
		});
	}

	[Test]
	public void MoveArrow_WhenArrowMisses_SelectionRemainsPending()
	{
		_generator.SetPositions(8);

		var bet = _engine.PlaceBet(
			10m,
			[7]);

		_engine.MoveArrow();

		var updatedBet = _engine.GetBet(bet.Id);
		Assert.That(updatedBet, Is.Not.Null);

		Assert.That(
			updatedBet!.Selections.Single().Status,
			Is.EqualTo(BetSelectionStatus.Pending));
	}

	[Test]
	public void MoveArrow_AfterTenMisses_SelectionLoses()
	{
		_generator.SetPositions(
			0, 1, 2, 3, 4,
			5, 6, 8, 9, 10);

		var bet = _engine.PlaceBet(
			10m,
			[7]);

		for (var i = 0; i < 10; i++) _engine.MoveArrow();

		var updatedBet = _engine.GetBet(bet.Id);
		Assert.That(updatedBet, Is.Not.Null);

		var selection = updatedBet!.Selections.Single();

		Assert.Multiple(() =>
		{
			Assert.That(
				selection.Status,
				Is.EqualTo(BetSelectionStatus.Lost));

			Assert.That(selection.Payout, Is.Zero);
		});
	}

	[Test]
	public void MoveArrow_HitOnTenthMovement_SelectionWins()
	{
		_generator.SetPositions(
			0, 1, 2, 3, 4,
			5, 6, 8, 9, 7);

		var bet = _engine.PlaceBet(
			10m,
			[7]);

		for (var i = 0; i < 10; i++) _engine.MoveArrow();

		var updatedBet = _engine.GetBet(bet.Id);
		Assert.That(updatedBet, Is.Not.Null);

		Assert.That(
			updatedBet!.Selections.Single().Status,
			Is.EqualTo(BetSelectionStatus.Won));
	}

	[Test]
	public void MoveArrow_WonSelectionCannotWinTwice()
	{
		_generator.SetPositions(7, 7);

		var bet = _engine.PlaceBet(
			10m,
			[7]);

		_engine.MoveArrow();

		var firstResult = _engine.GetBet(bet.Id)!;
		var firstPayout = firstResult.Selections.Single().Payout;

		_engine.MoveArrow();

		var secondResult = _engine.GetBet(bet.Id)!;

		Assert.Multiple(() =>
		{
			Assert.That(
				secondResult.Selections.Single().Status,
				Is.EqualTo(BetSelectionStatus.Won));

			Assert.That(
				secondResult.Selections.Single().Payout,
				Is.EqualTo(firstPayout));
		});
	}

	[Test]
	public void MoveArrow_MultipleSelections_SettleIndependently()
	{
		_generator.SetPositions(
			3, 5, 0, 1, 2,
			4, 6, 8, 9, 10);

		var bet = _engine.PlaceBet(
			12m,
			[3, 5, 7]);

		for (var i = 0; i < 10; i++) _engine.MoveArrow();

		var updatedBet = _engine.GetBet(bet.Id)!;

		Assert.Multiple(() =>
		{
			Assert.That(
				updatedBet.Selections.Single(s => s.BlockId == 3).Status,
				Is.EqualTo(BetSelectionStatus.Won));

			Assert.That(
				updatedBet.Selections.Single(s => s.BlockId == 5).Status,
				Is.EqualTo(BetSelectionStatus.Won));

			Assert.That(
				updatedBet.Selections.Single(s => s.BlockId == 7).Status,
				Is.EqualTo(BetSelectionStatus.Lost));
		});
	}

	[Test]
	public void PlaceBet_MultiplierRemainsLocked()
	{
		var bet = _engine.PlaceBet(
			10m,
			[7]);

		var lockedMultiplier =
			bet.Selections.Single().LockedMultiplier;

		_engine.UpdateMultipliers();

		var updatedBet = _engine.GetBet(bet.Id)!;

		Assert.That(
			updatedBet.Selections.Single().LockedMultiplier,
			Is.EqualTo(lockedMultiplier));
	}

	[Test]
	public void GetBet_UnknownId_ReturnsNull()
	{
		var result = _engine.GetBet(Guid.NewGuid());

		Assert.That(result, Is.Null);
	}
}