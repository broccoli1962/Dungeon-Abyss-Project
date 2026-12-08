using System;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>오른손에 배치한 모델 중 선택된 아이템 하나를 표시한다.</summary>
    public sealed class PlayerHandItems : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            public int ItemId;
            public GameObject Model;
            public WeaponHitVolume Weapon;
        }

        [SerializeField] private Entry[] _items;
        [SerializeField] private PlayerCombatController _combat;

        /// <summary>장착할 수 있는 아이템 ID 또는 빈손을 반환한다.</summary>
        public int ResolveItemId(int itemId)
        {
            foreach (var item in _items)
                if (item.ItemId == itemId && item.Model != null)
                    return itemId;

            return 0;
        }

        /// <summary>모델을 전환하고 현재 무기의 타격 범위를 연결한다.</summary>
        public void Show(int itemId)
        {
            WeaponHitVolume weapon = null;
            foreach (var item in _items)
            {
                bool selected = item.ItemId == itemId;
                item.Model.SetActive(selected);
                if (selected)
                    weapon = item.Weapon;
            }
            _combat.SetWeapon(weapon);
        }
    }
}
