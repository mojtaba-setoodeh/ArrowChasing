namespace ArrowChasing.Core;

public sealed class RandomArrowPositionGenerator
	: IArrowPositionGenerator
{
	public int NextPosition(int blockCount)
	{
		return Random.Shared.Next(blockCount);
	}
}