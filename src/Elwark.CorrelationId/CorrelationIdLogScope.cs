using System.Collections;

namespace Elwark.CorrelationId;

/// <summary>
///     Lightweight single-entry structured logging scope for the correlation ID.
/// </summary>
public readonly struct CorrelationIdLogScope(string key, string value)
    : IReadOnlyList<KeyValuePair<string, object?>>
{
    public int Count => 1;

    public KeyValuePair<string, object?> this[int index] =>
        index == 0
            ? new KeyValuePair<string, object?>(key, value)
            : throw new ArgumentOutOfRangeException(nameof(index));

    public Enumerator GetEnumerator() => new(key, value);

    IEnumerator<KeyValuePair<string, object?>> IEnumerable<KeyValuePair<string, object?>>.GetEnumerator() =>
        GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() => $"{key}:{value}";

    public struct Enumerator(string key, string value) : IEnumerator<KeyValuePair<string, object?>>
    {
        private bool _moved;

        public KeyValuePair<string, object?> Current { get; private set; }

        readonly object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_moved)
                return false;

            _moved = true;
            Current = new KeyValuePair<string, object?>(key, value);
            return true;
        }

        public void Reset()
        {
            _moved = false;
            Current = default;
        }

        public readonly void Dispose()
        {
        }
    }
}
