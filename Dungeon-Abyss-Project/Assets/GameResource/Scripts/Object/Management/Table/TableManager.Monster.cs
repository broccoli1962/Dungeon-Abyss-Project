using System.Collections.Generic;

namespace DdaIT.Object.Management
{
    public partial class TableManager
    {
        private readonly Dictionary<int, MonsterData> _monstersById = new();

        #region Internal Methods

        private void CreateMonsterDict_Internal()
        {
            _monstersById.Clear();
            foreach (var row in _tableLinker.MonsterTable.dataList)
                _monstersById.TryAdd(row.id, row);
        }

        private bool TryGetMonster_Internal(int id, out MonsterData monster) => _monstersById.TryGetValue(id, out monster);

        #endregion

        #region Static Public Methods

        /// <summary>몬스터 ID로 원본 데이터를 조회한다.</summary>
        public static bool TryGetMonster(int id, out MonsterData monster)
        {
            monster = null;
            var manager = Instance;
            return manager != null && manager.TryGetMonster_Internal(id, out monster);
        }

        #endregion
    }
}
