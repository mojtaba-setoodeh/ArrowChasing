namespace ArrowChasing.Core;

public interface IArrowPositionGenerator
{
	int NextPosition(int blockCount);
}