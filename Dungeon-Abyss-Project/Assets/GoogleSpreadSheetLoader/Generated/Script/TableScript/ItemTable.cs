using System.Collections.Generic;
using TableData;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemTable", menuName = "Tables/ItemTable")]
public class ItemTable : ScriptableObject, ITable
{
    public List<ItemData> dataList = new List<ItemData>();

	public void SetData(List<List<string>> data)
	{
		dataList = new List<ItemData>();
		foreach (var item in data)
		{
			ItemData newData = new();
			newData.SetData(item);
			dataList.Add(newData);
		}
	}
}
