using System.Collections.Generic;

namespace DdaIT.Object.Management
{
    public partial class TableManager
    {
        private readonly Dictionary<int, MonsterData> _monstersById = new();

        private void CreateMonsterDict()
        {
            _monstersById.Clear();
            foreach (var row in _tableLinker.MonsterTable.dataList)
                _monstersById.TryAdd(row.id, row);
        }

        /// <summary>몬스터 ID로 원본 데이터를 조회한다.</summary>
        public static bool TryGetMonster(int id, out MonsterData monster)
        {
            monster = null;
            var manager = Instance;
            return manager != null && manager._monstersById.TryGetValue(id, out monster);
        }
    }
}
