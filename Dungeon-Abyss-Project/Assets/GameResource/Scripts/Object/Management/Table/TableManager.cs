using DdaIT.Util.Management;
using TableData;
using UnityEngine;

namespace DdaIT.Object.Management
{
    public partial class TableManager : SingletonGameObject<TableManager>
    {
        private TableLinker _tableLinker;
        private bool _isInitialized;

        public static bool IsInitialized => Instance != null && Instance._isInitialized;

        /// <summary>GSSL에서 생성한 아이템과 몬스터 테이블을 로드한다.</summary>
        public static void Init() => Instance.Init_Internal();

        private void Init_Internal()
        {
            if (_isInitialized)
                return;

            _tableLinker = Resources.Load<TableLinker>("TableLinker");
            if (_tableLinker == null || _tableLinker.ItemTable == null || _tableLinker.MonsterTable == null)
            {
                Debug.LogError("[TableManager] TableLinker의 ItemTable과 MonsterTable 연결을 확인하세요.");
                return;
            }

            CreateItemDict();
            CreateMonsterDict();
            _isInitialized = true;
        }
    }
}
