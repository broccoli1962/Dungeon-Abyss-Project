using System;
using R3;

namespace DdaIT.Object.Character.Player
{
    public sealed class LocalPlayerInventory : IDisposable
    {
        internal const int SlotCount = 20;

        // 퀵슬롯 5칸과 가방 15칸.
        private readonly (int ItemId, int Count)[] _slots = new (int, int)[SlotCount];

        private readonly Subject<Unit> _changed = new();
        public Observable<Unit> Changed => _changed;

        /// <summary>인벤토리 변경 알림을 정리한다.</summary>
        public void Dispose() => _changed.Dispose();

        /// <summary>해당 슬롯에 들어 있는 아이템 수량을 반환한다.</summary>
        public int GetCount(int index) => index >= 0 && index < _slots.Length ? _slots[index].Count : 0;

        /// <summary>차 있는 슬롯의 아이템 ID와 수량을 읽는다.</summary>
        public bool TryGetSlot(int index, out int itemId, out int count)
        {
            count = GetCount(index);
            itemId = count > 0 ? _slots[index].ItemId : 0;
            return count > 0;
        }

        /// <summary>아이템 한 개를 같은 종류의 스택 또는 빈 슬롯에 추가한다.</summary>
        public bool TryAdd(ItemData item)
        {
            if (item == null || item.maxStack < 1)
                return false;

            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.Count > 0 && (slot.ItemId != item.id || slot.Count >= item.maxStack))
                    continue;

                _slots[i] = (item.id, slot.Count + 1);
                _changed.OnNext(Unit.Default);
                return true;
            }

            return false;
        }

        /// <summary>기존 스택부터 채운 뒤 빈 슬롯에 나눠 담고 실제 추가된 수량을 반환한다.</summary>
        public int AddStack(ItemData item, int count)
        {
            if (item == null || item.maxStack < 1 || count <= 0)
                return 0;

            int remaining = count;
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var slot = _slots[i];
                if (slot.Count <= 0 || slot.ItemId != item.id || slot.Count >= item.maxStack)
                    continue;

                int amount = Math.Min(remaining, item.maxStack - slot.Count);
                _slots[i] = (item.id, slot.Count + amount);
                remaining -= amount;
            }

            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i].Count != 0)
                    continue;

                int amount = Math.Min(remaining, item.maxStack);
                _slots[i] = (item.id, amount);
                remaining -= amount;
            }

            int added = count - remaining;
            if (added > 0)
                _changed.OnNext(Unit.Default);
            return added;
        }

        internal bool TryConsumeOne(int index, int expectedId)
        {
            if (!TryGetSlot(index, out int id, out int count) || id != expectedId) return false;
            _slots[index] = count == 1 ? default : (id, count - 1);
            _changed.OnNext(Unit.Default);
            return true;
        }

        internal void ApplySnapshot(UnityEngine.Vector2Int[] stacks)
        {
            for (int i = 0; i < SlotCount; i++)
                _slots[i] = (stacks[i].x, stacks[i].y);
            HeldStack = (stacks[SlotCount].x, stacks[SlotCount].y);
            _changed.OnNext(Unit.Default);
        }

        public (int ItemId, int Count) HeldStack { get; private set; }

        /// <summary>커서 스택 전체를 비우고 변경을 알린다.</summary>
        public void DiscardHeldStack()
        {
            if (HeldStack.Count == 0)
                return;

            HeldStack = default;
            _changed.OnNext(Unit.Default);
        }

        /// <summary>빈손이면 스택을 집고, 들고 있으면 배치하거나 교환한다.</summary>
        public bool TryClickSlot(int index, bool rightClick, int heldStackLimit)
        {
            if (index < 0 || index >= _slots.Length)
                return false;

            var slot = _slots[index];
            var held = HeldStack;
            if (held.Count == 0)
            {
                if (slot.Count == 0)
                    return false;

                int remaining = rightClick ? slot.Count / 2 : 0;
                HeldStack = (slot.ItemId, slot.Count - remaining);
                _slots[index] = remaining > 0 ? (slot.ItemId, remaining) : default;
            }
            else if (slot.Count == 0 || slot.ItemId == held.ItemId)
            {
                int amount = Math.Min(rightClick ? 1 : held.Count, heldStackLimit - slot.Count);
                if (amount <= 0)
                    return false;

                _slots[index] = (held.ItemId, slot.Count + amount);
                HeldStack = held.Count > amount ? (held.ItemId, held.Count - amount) : default;
            }
            else
            {
                if (rightClick)
                    return false;

                _slots[index] = held;
                HeldStack = slot;
            }

            _changed.OnNext(Unit.Default);
            return true;
        }

        /// <summary>슬롯 이동 교환, 같은 아이템일 경우 병합.</summary>
        public bool TryMove(int fromIndex, int toIndex, int maxStack)
        {
            if(fromIndex < 0 || fromIndex >= _slots.Length || toIndex < 0 || toIndex >= _slots.Length || fromIndex == toIndex || maxStack < 1)
                return false;

            var fromSlot = _slots[fromIndex];
            var toSlot = _slots[toIndex];

            if(fromSlot.Count <= 0)
                return false;

            // 같은 아이템이고 toSlot이 가득 차거나 차지 않는 경우 계산
            if(toSlot.Count > 0 && toSlot.ItemId == fromSlot.ItemId)
            {
                int movedCount = Math.Min(fromSlot.Count, maxStack - toSlot.Count);
                if(movedCount <= 0)
                    return false;

                int remainingCount = fromSlot.Count - movedCount;
                _slots[fromIndex] = remainingCount > 0 ? (fromSlot.ItemId, remainingCount) : default;
                _slots[toIndex] = (toSlot.ItemId, toSlot.Count + movedCount);
            }
            else
            {
                //빈 슬롯일 시 이동, 다른 아이템일 경우 교환
                _slots[fromIndex] = toSlot;
                _slots[toIndex] = fromSlot;
            }

            _changed.OnNext(Unit.Default);
            return true;
        }
    }
}
