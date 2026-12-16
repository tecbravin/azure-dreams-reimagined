using System.Collections.Generic;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Own the native GUIStyle references at this layer too: evicting a fitted
        // source in InventoryLayout alone cannot release a key held by CrispText.
        private sealed class CrispStyleCache<TKey, TValue>
        {
            private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _entries = new();
            private readonly LinkedList<(TKey Key, TValue Value)> _recent = new();
            private readonly int _capacity, _batch;
            internal int Count => _entries.Count;
            internal CrispStyleCache(int capacity, int batch) { _capacity = capacity; _batch = batch; }
            internal bool TryGetValue(TKey key, out TValue value)
            {
                if (!_entries.TryGetValue(key, out var node)) { value = default; return false; }
                _recent.Remove(node); _recent.AddLast(node);
                value = node.Value.Value;
                return true;
            }
            internal TValue this[TKey key]
            {
                set
                {
                    if (_entries.TryGetValue(key, out var existing))
                    {
                        existing.Value = (key, value);
                        _recent.Remove(existing); _recent.AddLast(existing);
                        return;
                    }
                    if (_entries.Count >= _capacity)
                        for (int i = 0; i < _batch && _recent.First != null; i++)
                        {
                            _entries.Remove(_recent.First.Value.Key);
                            _recent.RemoveFirst();
                        }
                    _entries.Add(key, _recent.AddLast((key, value)));
                }
            }
        }
    }
}
