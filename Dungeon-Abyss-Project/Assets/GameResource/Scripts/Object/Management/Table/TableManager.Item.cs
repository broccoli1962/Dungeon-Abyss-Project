using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;

namespace DdaIT.Object.Management
{
    public partial class TableManager
    {
        private readonly Dictionary<int, ItemData> _itemsById = new();
        private readonly Dictionary<string, Sprite> _itemIcons = new();

        private void CreateItemDict()
        {
            _itemsById.Clear();
            var atlas = ResourceManager.LoadResource<SpriteAtlas>("InvItems");
            foreach (var row in _tableLinker.ItemTable.dataList)
            {
                _itemsById.TryAdd(row.id, row);
                if (atlas == null || string.IsNullOrEmpty(row.iconKey) || _itemIcons.ContainsKey(row.iconKey))
                    continue;

                var icon = atlas.GetSprite(row.iconKey);
                if (icon == null)
                    Debug.LogWarning($"[TableManager] InvItems에 아이콘이 없습니다: {row.iconKey} (아이템 {row.id})");
                else
                    _itemIcons.Add(row.iconKey, icon);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            const int bowId = DdaIT.Object.Character.Player.PlayerHandItems.BowId;
            var bow = new ItemData();
            bow.SetData(new List<string> { bowId.ToString(), "TestBow", "테스트 활", "Equipment", "1", "" });
            _itemsById.TryAdd(bowId, bow);
#endif
            destroyCancellationToken.Register(ClearItemIcons);
        }

        private void ClearItemIcons()
        {
            foreach (var icon in _itemIcons.Values)
                Destroy(icon);
            _itemIcons.Clear();
        }

        /// <summary>아이콘 키로 초기화 시 저장한 인벤토리 스프라이트를 조회한다.</summary>
        public static bool TryGetItemIcon(string iconKey, out Sprite icon)
        {
            icon = null;
            var manager = Instance;
            return manager != null && !string.IsNullOrEmpty(iconKey) && manager._itemIcons.TryGetValue(iconKey, out icon);
        }

        /// <summary>아이템 ID로 원본 데이터를 조회한다.</summary>
        public static bool TryGetItem(int id, out ItemData item)
        {
            item = null;
            var manager = Instance;
            return manager != null && manager._itemsById.TryGetValue(id, out item);
        }
    }
}
