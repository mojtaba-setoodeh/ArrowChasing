using ArrowChasing.Core;

namespace ArrowChasing.UnitTests;

public sealed class FakeArrowPositionGenerator
	: IArrowPositionGenerator
{
	private readonly Queue<int> _positions = new();

	public void SetPositions(params int[] positions)
	{
		_positions.Clear();

		foreach (var position in positions)
		{
			_positions.Enqueue(position);
		}
	}

	public int NextPosition(int blockCount)
	{
		if (_positions.Count == 0)
		{
			throw new InvalidOperationException(
				"No test arrow positions remain.");
		}

		var position = _positions.Dequeue();

		if (position < 0 || position >= blockCount)
		{
			throw new ArgumentOutOfRangeException(
				nameof(position));
		}

		return position;
	}
}