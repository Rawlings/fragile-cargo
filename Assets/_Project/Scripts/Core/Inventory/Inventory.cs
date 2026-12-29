using System;

namespace FragileCargo.Core.Items
{
    /// <summary>
    /// A fixed number of slots holding stacks of <see cref="ItemId"/>. Pure C#, no engine. Adding fills partial stacks of the same item first
    /// (lowest slot first), then empty slots. All-or-nothing variants (<see cref="TryAdd"/>, <see cref="TryRemove"/>) never change anything on failure.
    /// </summary>
    public sealed class Inventory
    {
        private ItemId[] _ids;
        private int[] _counts;

        public Inventory(int slots)
        {
            if (slots < 1) throw new ArgumentOutOfRangeException(nameof(slots));
            _ids = new ItemId[slots];
            _counts = new int[slots];
        }

        public int SlotCount => _ids.Length;

        /// <summary>Grows (or, with everything beyond the new size empty, shrinks) to exactly <paramref name="slots"/> slots. Items in cut slots are lost.</summary>
        public void Resize(int slots)
        {
            if (slots < 1 || slots == _ids.Length) return;
            Array.Resize(ref _ids, slots);
            Array.Resize(ref _counts, slots);
            Changed?.Invoke();
        }

        /// <summary>Makes sure there are at least <paramref name="slots"/> slots (never shrinks).</summary>
        public void EnsureSlots(int slots)
        {
            if (slots > _ids.Length) Resize(slots);
        }

        /// <summary>Raised after any slot changes, with that slot's index (once per touched slot).</summary>
        public event Action<int> SlotChanged;

        /// <summary>Raised once after a whole operation (add/remove/clear) that changed something.</summary>
        public event Action Changed;

        /// <summary>Drops every listener (static hubs survive Enter Play Mode without a domain reload).</summary>
        public void ClearListeners() { SlotChanged = null; Changed = null; }

        public ItemStack Get(int slot) => new ItemStack(_ids[slot], _counts[slot]);

        public int UsedSlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _counts.Length; i++) if (_counts[i] > 0) n++;
                return n;
            }
        }

        /// <summary>Total weight of everything in kilograms.</summary>
        public float TotalWeight
        {
            get
            {
                float w = 0f;
                for (int i = 0; i < _counts.Length; i++) if (_counts[i] > 0) w += _counts[i] * (ItemCatalog.Get(_ids[i])?.Weight ?? 0f);
                return w;
            }
        }

        /// <summary>How many of this item the inventory holds in total.</summary>
        public int Count(ItemId id)
        {
            int n = 0;
            for (int i = 0; i < _ids.Length; i++) if (_ids[i] == id) n += _counts[i];
            return n;
        }

        /// <summary>How many more of this item would fit (partial stacks plus empty slots).</summary>
        public int Space(ItemId id)
        {
            int stack = ItemCatalog.StackSize(id);
            if (stack <= 0) return 0;
            int room = 0;
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_counts[i] == 0) room += stack;
                else if (_ids[i] == id) room += stack - _counts[i];
            }

            return room;
        }

        public bool CanFit(ItemId id, int count) => count > 0 && Space(id) >= count;

        /// <summary>Add all of <paramref name="count"/> or nothing.</summary>
        public bool TryAdd(ItemId id, int count)
        {
            if (!CanFit(id, count)) return false;
            Add(id, count);
            return true;
        }

        /// <summary>Add as many as fit; returns how many did NOT fit.</summary>
        public int Add(ItemId id, int count)
        {
            int stack = ItemCatalog.StackSize(id);
            if (stack <= 0 || count <= 0) return Math.Max(0, count);
            int left = count;
            bool any = false;
            for (int pass = 0; pass < 2 && left > 0; pass++)
            {
                for (int i = 0; i < _ids.Length && left > 0; i++)
                {
                    bool match = pass == 0 ? (_ids[i] == id && _counts[i] > 0 && _counts[i] < stack) : _counts[i] == 0;
                    if (!match) continue;
                    int put = Math.Min(left, stack - _counts[i]);
                    _ids[i] = id;
                    _counts[i] += put;
                    left -= put;
                    any = true;
                    SlotChanged?.Invoke(i);
                }
            }

            if (any) Changed?.Invoke();
            return left;
        }

        /// <summary>Remove exactly <paramref name="count"/> of an item (taken from the last stacks first) or nothing.</summary>
        public bool TryRemove(ItemId id, int count)
        {
            if (count <= 0 || Count(id) < count) return false;
            int left = count;
            for (int i = _ids.Length - 1; i >= 0 && left > 0; i--)
            {
                if (_ids[i] != id || _counts[i] == 0) continue;
                int take = Math.Min(left, _counts[i]);
                _counts[i] -= take;
                if (_counts[i] == 0) _ids[i] = ItemId.None;
                left -= take;
                SlotChanged?.Invoke(i);
            }

            Changed?.Invoke();
            return true;
        }

        /// <summary>Take up to <paramref name="count"/> (0 = the whole stack) out of one slot and return what came out.</summary>
        public ItemStack Take(int slot, int count = 0)
        {
            if (_counts[slot] == 0) return default;
            int take = count <= 0 ? _counts[slot] : Math.Min(count, _counts[slot]);
            var taken = new ItemStack(_ids[slot], take);
            _counts[slot] -= take;
            if (_counts[slot] == 0) _ids[slot] = ItemId.None;
            SlotChanged?.Invoke(slot);
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Overwrite a slot (network mirror / loading). Count is clamped to the item's stack size.</summary>
        public void SetSlot(int slot, ItemId id, int count)
        {
            int stack = ItemCatalog.StackSize(id);
            if (stack <= 0 || count <= 0) { id = ItemId.None; count = 0; }
            else count = Math.Min(count, stack);
            if (_ids[slot] == id && _counts[slot] == count) return;
            _ids[slot] = id;
            _counts[slot] = count;
            SlotChanged?.Invoke(slot);
            Changed?.Invoke();
        }

        public void Clear()
        {
            bool any = false;
            for (int i = 0; i < _ids.Length; i++)
            {
                if (_counts[i] == 0) continue;
                _ids[i] = ItemId.None;
                _counts[i] = 0;
                any = true;
                SlotChanged?.Invoke(i);
            }

            if (any) Changed?.Invoke();
        }

        /// <summary>Move up to <paramref name="count"/> (0 = all) of a slot into another inventory; whatever does not fit stays. Returns how many moved.</summary>
        public int MoveTo(int slot, Inventory target, int count = 0)
        {
            ItemStack s = Get(slot);
            if (s.IsEmpty) return 0;
            int want = count <= 0 ? s.Count : Math.Min(count, s.Count);
            int fit = Math.Min(want, target.Space(s.Id));
            if (fit <= 0) return 0;
            Take(slot, fit);
            target.Add(s.Id, fit);
            return fit;
        }
    }
}
