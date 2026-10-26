using ArrowChasing.Api.Contracts;
using ArrowChasing.Core;
using Microsoft.AspNetCore.Mvc;

namespace ArrowChasing.Api.Controllers;

[ApiController]
[Route("api/bets")]
public class BetsController(IGameEngine gameEngine) : ControllerBase
{
	[HttpPost]
	public IActionResult PlaceBet(
		[FromBody] PlaceBetRequest request)
	{
		try
		{
			var bet = gameEngine.PlaceBet(
				request.TotalStake,
				request.BlockIds);

			return Ok(bet);
		}
		catch (ArgumentException exception)
		{
			return BadRequest(new
			{
				Error = exception.Message
			});
		}
		catch (OverflowException)
		{
			return BadRequest(new
			{
				Error = "Stake amount is too large."
			});
		}
	}

	[HttpGet("{betId:guid}")]
	public IActionResult GetBet(Guid betId)
	{
		var bet = gameEngine.GetBet(betId);

		if (bet is null)
		{
			return NotFound();
		}

		return Ok(bet);
	}
}