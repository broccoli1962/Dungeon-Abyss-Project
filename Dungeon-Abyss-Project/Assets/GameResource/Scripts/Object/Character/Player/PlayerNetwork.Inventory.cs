using System;
using DdaIT.AddressableKey;
using DdaIT.Object.Character.Player;
using DdaIT.Object.Common;
using DdaIT.Object.Management;
using R3;
using Unity.Netcode;
using UnityEngine;

namespace DdaIT.Object.Character
{
    public partial class PlayerNetwork
    {
        private IDisposable _inventoryReplication;
        private bool CanEditInventory => IsSpawned && _pawn.CanAct && !IsUsingConsumable;

        private void SpawnInventory()
        {
            _driver.BindInventoryNetwork(this);
            if (IsServer)
                _inventoryReplication = _driver.Inventory.Changed.Subscribe(_ => SendInventorySnapshot());
            RefreshInventoryOwner();
        }

        private void DespawnInventory()
        {
            _inventoryReplication?.Dispose();
            _inventoryReplication = null;
            _driver.BindInventoryNetwork(null);
        }

        private void RefreshInventoryOwner()
        {
            if (IsSpawned && IsOwner && !IsServer)
                RequestInventorySnapshotRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestInventorySnapshotRpc() => SendInventorySnapshot();

        private void SendInventorySnapshot()
        {
            if (IsOwner || !IsSpawned) return;
            var inventory = _driver.Inventory;
            var snapshot = new Vector2Int[LocalPlayerInventory.SlotCount + 1];
            for (int i = 0; i < LocalPlayerInventory.SlotCount; i++)
                if (inventory.TryGetSlot(i, out int id, out int count))
                    snapshot[i] = new Vector2Int(id, count);
            var held = inventory.HeldStack;
            snapshot[LocalPlayerInventory.SlotCount] = new Vector2Int(held.ItemId, held.Count);
            ApplyInventorySnapshotRpc(snapshot);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ApplyInventorySnapshotRpc(Vector2Int[] snapshot)
        {
            if (!IsServer) _driver.Inventory.ApplySnapshot(snapshot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RequestInventoryClickRpc(int index, bool rightClick)
        {
            if (!CanEditInventory) return;
            var inventory = _driver.Inventory;
            int limit = 0;
            if (inventory.HeldStack.Count > 0)
            {
                if (!TableManager.TryGetItem(inventory.HeldStack.ItemId, out var item)) return;
                limit = item.maxStack;
            }
            inventory.TryClickSlot(index, rightClick, limit);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RequestTestItemsRpc()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!CanEditInventory) return;
            foreach (int id in TestItems)
                if (TableManager.TryGetItem(id, out var item))
                    _driver.Inventory.TryAdd(item);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static readonly int[] TestItems = { TableManager.TestBowId, 1001, 1004, 1003 };
#endif

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RequestDropRpc()
        {
            if (!CanEditInventory) return;
            var held = _driver.Inventory.HeldStack;
            if (held.Count == 0) return;
            var prefab = ResourceManager.LoadComponent<ItemBox>(AddressableKeys.InGame.Get<ItemBox>());
            if (prefab == null) return;
            var pose = _pawn.ReadPose();
            var rotation = Quaternion.Euler(0, pose.Yaw, 0);
            var box = Instantiate(prefab, pose.Position + rotation * Vector3.forward * .5f, rotation);
            box.Initialize(held.ItemId, held.Count);
            box.NetworkObject.Spawn(destroyWithScene: true);
            _driver.Inventory.DiscardHeldStack();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RequestPickUpRpc(NetworkObjectReference boxRef)
        {
            if (!CanEditInventory || !boxRef.TryGet(out var obj, NetworkManager) ||
                !obj.TryGetComponent<ItemBox>(out var box) || !_driver.CanReach(box, _pawn.ReadPose().Position))
                return;
            box.PickUp(_driver.Inventory);
        }
    }
}
