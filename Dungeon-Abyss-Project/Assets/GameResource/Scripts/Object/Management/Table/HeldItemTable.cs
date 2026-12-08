using System;
using System.Collections.Generic;
using DdaIT.Object.Character.Player;
using UnityEngine;

namespace DdaIT.Object.Management
{
    /// <summary>아이템 테이블 행의 key로 행동과 장착 모델 주소를 연결한다.</summary>
    [Serializable]
    public sealed class HeldItemDefinition
    {
        [SerializeField] private string _itemKey;
        [SerializeField] private string _modelKey;
        [SerializeField] private HeldItemAction _action;
        [SerializeField] private HeldItemCarry _carryHands;
        [SerializeField] private AnimatorOverrideController _animatorOverride;

        [SerializeField] private Vector3 _hitCenter;
        [SerializeField] private Vector3 _hitHalfExtents;
        internal Vector3 HitCenter => _hitCenter;
        internal Vector3 HitHalfExtents => _hitHalfExtents;

        internal string ItemKey => _itemKey;
        public string ModelKey => _modelKey;
        public HeldItemAction Action => _action;
        public HeldItemCarry CarryHands => _carryHands;
        public AnimatorOverrideController AnimatorOverride => _animatorOverride;
    }

    [CreateAssetMenu(menuName = "Dungeon Abyss/Held Item Table")]
    public sealed class HeldItemTable : ScriptableObject
    {
        [SerializeField] private HeldItemDefinition[] _equipment;
        [SerializeField] private ItemData[] _localItems;

        internal void Index(Dictionary<string, HeldItemDefinition> equipment, Dictionary<int, ItemData> items)
        {
            foreach (var item in _localItems)
            {
                if (item != null && item.id > 0 && !string.IsNullOrWhiteSpace(item.key))
                    items.TryAdd(item.id, item);
            }
            foreach (var definition in _equipment)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.ItemKey))
                    continue;
                if (!equipment.TryAdd(definition.ItemKey, definition))
                    Debug.LogWarning($"[HeldItemTable] 중복된 장착 키입니다: {definition.ItemKey}", this);
            }
        }
    }
}
