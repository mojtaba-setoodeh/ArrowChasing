using ArrowChasing.Core;
using Microsoft.AspNetCore.SignalR;

namespace ArrowChasing.Api.Hubs;

public class GameHub(IGameEngine gameEngine) : Hub
{
	public override async Task OnConnectedAsync()
	{
		await Clients.Caller.SendAsync(
			"InitialGameState",
			new
			{
				ArrowPosition = gameEngine.CurrentPosition,
				Blocks = gameEngine.Blocks
			});

		await base.OnConnectedAsync();
	}
}