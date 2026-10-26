using ArrowChasing.Core;
using ArrowChasing.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ArrowChasing.UnitTests;

[TestFixture]
public class GameEngineCleanupTests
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
	public void CleanupSettledBets_ShouldKeepRecentlySettledBets()
	{
		var bet = _engine.PlaceBet(10m, new[] { 1 });

		// Ten movements guarantee that the bet settles.
		for (var i = 0; i < 10; i++)
		{
			_engine.MoveArrow();
		}

		// Act
		var removed = _engine.CleanupSettledBets(
			DateTimeOffset.UtcNow.AddMinutes(-5));

		// Assert
		Assert.Multiple(() =>
		{
			Assert.That(removed, Is.Zero);
			Assert.That(_engine.GetBet(bet.Id), Is.Not.Null);
			Assert.That(
				_engine.GetBet(bet.Id)!.SettledAtUtc,
				Is.Not.Null);
		});
	}

	[Test]
	public void CleanupSettledBets_ShouldRemoveExpiredSettledBets()
	{
		var bet = _engine.PlaceBet(10m, new[] { 1 });

		for (var i = 0; i < 10; i++)
		{
			_engine.MoveArrow();
		}

		// Simulate cleanup after the retention period.
		var futureCutoff = DateTimeOffset.UtcNow.AddMinutes(1);

		// Act
		var removed = _engine.CleanupSettledBets(futureCutoff);

		// Assert
		Assert.Multiple(() =>
		{
			Assert.That(removed, Is.EqualTo(1));
			Assert.That(_engine.GetBet(bet.Id), Is.Null);
		});
	}
}