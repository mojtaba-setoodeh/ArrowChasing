using ArrowChasing.Core;
using ArrowChasing.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ArrowChasing.UnitTests;

[TestFixture]
public class GameEngineConcurrencyTests
{

	private GameEngine _engine;

	[SetUp]
	public void SetUp()
	{
		var settings = new GameSettings
		{
			BetExpirationMovements = 10,
			SettledBetRetentionMinutes = 5
		};

		_engine = new GameEngine(
			new RandomArrowPositionGenerator(),
			Options.Create(settings));

	}

	[Test]
	public async Task PlaceBet_WhenCalledConcurrently_ShouldCreateIndependentBets()
	{
		// Arrange
		const int playerCount = 100;

		using var start = new ManualResetEventSlim(false);

		var tasks = Enumerable.Range(0, playerCount)
			.Select(_ => Task.Run(() =>
			{
				start.Wait();

				return _engine.PlaceBet(
					totalStake: 10m,
					blockIds: [1, 5, 10]);
			}))
			.ToArray();

		// Act
		start.Set();

		var bets = await Task.WhenAll(tasks);

		// Assert
		Assert.Multiple(() =>
		{
			Assert.That(bets, Has.Length.EqualTo(playerCount));

			Assert.That(
				bets.Select(b => b.Id).Distinct().Count(),
				Is.EqualTo(playerCount));

			Assert.That(
				bets.All(b => b.TotalStake == 10m),
				Is.True);

			Assert.That(
				bets.All(b => b.Selections.Count == 3),
				Is.True);

			Assert.That(
				bets.All(b => _engine.GetBet(b.Id) is not null),
				Is.True);
		});
	}

	[Test]
	public async Task PlaceBet_WhileArrowMoves_ShouldMaintainValidMovementWindows()
	{
		// Arrange
		const int betCount = 100;
		const int movementCount = 100;

		using var start = new ManualResetEventSlim(false);

		var betTask = Task.Run(() =>
		{
			start.Wait();

			return Enumerable.Range(0, betCount)
				.Select(_ => _engine.PlaceBet(10m, [1, 5]))
				.ToArray();
		});

		var movementTask = Task.Run(() =>
		{
			start.Wait();

			for (var i = 0; i < movementCount; i++)
			{
				_engine.MoveArrow();
			}
		});

		// Act
		start.Set();

		await Task.WhenAll(betTask, movementTask);

		var bets = await betTask;

		// Assert
		Assert.Multiple(() =>
		{
			Assert.That(bets, Has.Length.EqualTo(betCount));

			Assert.That(
				bets.All(b =>
					b.ExpirationMovementNumber -
					b.StartMovementNumber == 10),
				Is.True);

			Assert.That(
				bets.All(b =>
					b.StartMovementNumber is >= 0 and <= movementCount),
				Is.True);

			Assert.That(
				bets.All(b => _engine.GetBet(b.Id) is not null),
				Is.True);
		});
	}

	[Test]
	public async Task UpdateMultipliers_WhilePlacingBets_ShouldPreserveLockedMultipliers()
	{
		using var start = new ManualResetEventSlim(false);

		var betTask = Task.Run(() =>
		{
			start.Wait();

			return Enumerable.Range(0, 100)
				.Select(_ => _engine.PlaceBet(10m, [1, 5]))
				.ToArray();
		});

		var multiplierTask = Task.Run(() =>
		{
			start.Wait();

			for (var i = 0; i < 100; i++)
			{
				_engine.UpdateMultipliers();
			}
		});

		// Act
		start.Set();

		await Task.WhenAll(betTask, multiplierTask);

		var bets = await betTask;

		// Assert
		Assert.Multiple(() =>
		{
			Assert.That(bets, Has.Length.EqualTo(100));

			Assert.That(
				bets.All(b =>
					b.Selections.All(s =>
						s.LockedMultiplier >= 1.10m &&
						s.LockedMultiplier <= 3.10m)),
				Is.True);

			Assert.That(
				bets.All(b =>
					_engine.GetBet(b.Id)!.Selections
						.Select(s => s.LockedMultiplier)
						.SequenceEqual(
							b.Selections.Select(s => s.LockedMultiplier))),
				Is.True);
		});
	}
}