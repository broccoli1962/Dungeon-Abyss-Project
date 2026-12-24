using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DdaIT.Object.Character.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.U2D;

namespace DdaIT.Object.Management
{
    public partial class TableManager
    {
        private readonly Dictionary<int, HeldItemView> _heldItems = new();
        private readonly Dictionary<int, UniTaskCompletionSource<HeldItemView>> _loadingHeldItems = new();
        private readonly Dictionary<int, ItemData> _itemsById = new();
        private readonly Dictionary<string, Sprite> _itemIcons = new();

        #region Internal Methods

        private void CreateItemDict_Internal()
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
            destroyCancellationToken.Register(ClearItemIcons_Internal);
        }

        private bool TryGetHeldItem_Internal(int id, out HeldItemView prefab) =>
            _heldItems.TryGetValue(id, out prefab) && prefab != null;

        private async UniTask<HeldItemView> PrepareHeldItemAsync_Internal(int id)
        {
            if (_heldItems.TryGetValue(id, out var prefab)) return prefab;
            if (!TryGetItem_Internal(id, out var row)) return null;
            if (_loadingHeldItems.TryGetValue(id, out var pending)) return await pending.Task;

            string address = $"Assets/GameResource/Prefab/InGame/HandItems/{row.key}.prefab";
            foreach (var locator in Addressables.ResourceLocators)
            {
                if (!locator.Locate(address, typeof(GameObject), out _)) continue;
                pending = new UniTaskCompletionSource<HeldItemView>();
                _loadingHeldItems.Add(row.id, pending);
                try
                {
                    prefab = await ResourceManager.LoadComponentAsync<HeldItemView>(address);
                    if (prefab != null) _heldItems[row.id] = prefab;
                    pending.TrySetResult(prefab);
                    return prefab;
                }
                catch (System.Exception e)
                {
                    if (this != null && !IsQuitting) ResourceManager.ReleaseResource(address);
                    Debug.LogError($"[TableManager] 장착 프리팹 로드 실패 ({row.key}): {e.Message}");
                    pending.TrySetResult(null);
                    return null;
                }
                finally
                {
                    _loadingHeldItems.Remove(row.id);
                }
            }
            // 손 모델이 등록되지 않은 일반 아이템도 ID별로 한 번만 확인한다.
            _heldItems[row.id] = null;
            return null;
        }

        private void ClearItemIcons_Internal()
        {
            foreach (var icon in _itemIcons.Values)
                Destroy(icon);
            _itemIcons.Clear();
        }

        private bool TryGetItemIcon_Internal(string iconKey, out Sprite icon)
        {
            icon = null;
            return !string.IsNullOrEmpty(iconKey) && _itemIcons.TryGetValue(iconKey, out icon);
        }

        private bool TryGetItem_Internal(int id, out ItemData item) => _itemsById.TryGetValue(id, out item);

        #endregion

        #region Static Public Methods

        /// <summary>이미 준비된 장착 프리팹을 아이템 ID로 조회한다.</summary>
        public static bool TryGetHeldItem(int id, out HeldItemView prefab)
        {
            prefab = null;
            var manager = Instance;
            return manager != null && manager.TryGetHeldItem_Internal(id, out prefab);
        }

        /// <summary>아이템 ID에 대응하는 장착 프리팹을 준비하고 동시 요청은 같은 로드를 기다린다.</summary>
        public static UniTask<HeldItemView> PrepareHeldItemAsync(int id)
        {
            var manager = Instance;
            return manager != null ? manager.PrepareHeldItemAsync_Internal(id) : UniTask.FromResult<HeldItemView>(null);
        }

        /// <summary>아이콘 키로 초기화 시 저장한 인벤토리 스프라이트를 조회한다.</summary>
        public static bool TryGetItemIcon(string iconKey, out Sprite icon)
        {
            icon = null;
            var manager = Instance;
            return manager != null && manager.TryGetItemIcon_Internal(iconKey, out icon);
        }

        /// <summary>아이템 ID로 원본 데이터를 조회한다.</summary>
        public static bool TryGetItem(int id, out ItemData item)
        {
            item = null;
            var manager = Instance;
            return manager != null && manager.TryGetItem_Internal(id, out item);
        }

        #endregion
    }
}
