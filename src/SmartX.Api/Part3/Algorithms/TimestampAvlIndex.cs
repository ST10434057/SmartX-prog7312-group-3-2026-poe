using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part3.Algorithms;

/// <summary>
/// Self-balancing AVL indexed by (UTC timestamp, reading ID). Duplicate timestamps are
/// allowed, packet IDs are deduplicated, and oldest entries are pruned at capacity.
/// Query complexity: O(log n + k) for a time range returning k readings.
/// </summary>
public sealed class TimestampAvlIndex(int capacity = 720)
{
    private sealed class Node(TelemetryReading value)
    {
        public TelemetryReading Value = value;
        public Node? Left;
        public Node? Right;
        public int Height = 1;
    }

    private readonly HashSet<long> _ids = [];
    private readonly int _capacity = Math.Clamp(capacity, 10, 20000);
    private Node? _root;
    public int Count => _ids.Count;
    public int Height => HeightOf(_root);
    private static int HeightOf(Node? n) => n?.Height ?? 0;
    private static int Compare(TelemetryReading a, TelemetryReading b)
    {
        var time = a.RecordedAt.UtcDateTime.Ticks.CompareTo(b.RecordedAt.UtcDateTime.Ticks);
        return time != 0 ? time : a.Id.CompareTo(b.Id);
    }
    private static void Update(Node n) => n.Height = 1 + Math.Max(HeightOf(n.Left), HeightOf(n.Right));
    private static Node RotateRight(Node root)
    {
        var pivot = root.Left!;
        root.Left = pivot.Right;
        pivot.Right = root;
        Update(root); Update(pivot);
        return pivot;
    }
    private static Node RotateLeft(Node root)
    {
        var pivot = root.Right!;
        root.Right = pivot.Left;
        pivot.Left = root;
        Update(root); Update(pivot);
        return pivot;
    }
    private static Node Balance(Node n)
    {
        Update(n);
        var factor = HeightOf(n.Left) - HeightOf(n.Right);
        if (factor > 1)
        {
            if (HeightOf(n.Left!.Left) < HeightOf(n.Left.Right)) n.Left = RotateLeft(n.Left);
            return RotateRight(n);
        }
        if (factor < -1)
        {
            if (HeightOf(n.Right!.Right) < HeightOf(n.Right.Left)) n.Right = RotateRight(n.Right);
            return RotateLeft(n);
        }
        return n;
    }
    private static Node Insert(Node? current, TelemetryReading value)
    {
        if (current is null) return new Node(value);
        if (Compare(value, current.Value) < 0) current.Left = Insert(current.Left, value);
        else current.Right = Insert(current.Right, value);
        return Balance(current);
    }
    private static Node? RemoveMin(Node n, out TelemetryReading removed)
    {
        if (n.Left is null)
        {
            removed = n.Value;
            return n.Right;
        }
        n.Left = RemoveMin(n.Left, out removed);
        return Balance(n);
    }
    public bool Add(TelemetryReading reading)
    {
        if (!_ids.Add(reading.Id)) return false;
        _root = Insert(_root, reading);
        while (_ids.Count > _capacity)
        {
            _root = RemoveMin(_root!, out var removed);
            _ids.Remove(removed.Id);
        }
        return true;
    }

    public (IReadOnlyList<TelemetryReading> Items, int Visited) Query(DateTimeOffset? from,
        DateTimeOffset? to, int limit = 100)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("from must not be after to");
        var found = new List<TelemetryReading>();
        var visited = 0;
        // Traverse branches only when their timestamp keys can intersect the requested range.
        void Visit(Node? node)
        {
            if (node is null) return;
            visited++;
            var t = node.Value.RecordedAt;
            if (!from.HasValue || t >= from.Value) Visit(node.Left);
            if ((!from.HasValue || t >= from.Value) && (!to.HasValue || t <= to.Value))
                found.Add(node.Value);
            if (!to.HasValue || t <= to.Value) Visit(node.Right);
        }
        Visit(_root);
        return (found.TakeLast(Math.Clamp(limit, 1, 1000)).Reverse().ToArray(), visited);
    }
}
