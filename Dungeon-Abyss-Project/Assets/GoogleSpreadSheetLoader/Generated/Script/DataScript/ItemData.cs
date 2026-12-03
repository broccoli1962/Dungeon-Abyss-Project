using System;
using System.Collections.Generic;
using TableData;
using UnityEngine;

[Serializable]
public partial class ItemData : IData
{
    public int id => _id;
    [SerializeField] private int _id;

    public string key => _key;
    [SerializeField] private string _key;

    public string displayName => _displayName;
    [SerializeField] private string _displayName;

    public string category => _category;
    [SerializeField] private string _category;

    public int maxStack => _maxStack;
    [SerializeField] private int _maxStack;

    public string iconKey => _iconKey;
    [SerializeField] private string _iconKey;

	public void SetData(List<string> data)
	{
		if (data.Count > 0 && !string.IsNullOrEmpty(data[0]))
		{
			_id = int.Parse(data[0]);
		}
		_key = data.Count > 1 ? data[1] : string.Empty;
		_displayName = data.Count > 2 ? data[2] : string.Empty;
		_category = data.Count > 3 ? data[3] : string.Empty;
		if (data.Count > 4 && !string.IsNullOrEmpty(data[4]))
		{
			_maxStack = int.Parse(data[4]);
		}
		_iconKey = data.Count > 5 ? data[5] : string.Empty;
	}
}
