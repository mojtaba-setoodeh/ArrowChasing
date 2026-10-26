namespace ArrowChasing.Api.Contracts;

public record PlaceBetRequest(
	decimal TotalStake,
	int[] BlockIds);