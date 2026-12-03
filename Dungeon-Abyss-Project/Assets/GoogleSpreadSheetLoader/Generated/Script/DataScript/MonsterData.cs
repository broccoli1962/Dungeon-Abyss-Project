using System;
using System.Collections.Generic;
using TableData;
using UnityEngine;

[Serializable]
public partial class MonsterData : IData
{
    public int id => _id;
    [SerializeField] private int _id;

    public string key => _key;
    [SerializeField] private string _key;

    public string displayName => _displayName;
    [SerializeField] private string _displayName;

    public int maxHp => _maxHp;
    [SerializeField] private int _maxHp;

    public int attack => _attack;
    [SerializeField] private int _attack;

    public float walkSpeed => _walkSpeed;
    [SerializeField] private float _walkSpeed;

    public float runSpeed => _runSpeed;
    [SerializeField] private float _runSpeed;

	public void SetData(List<string> data)
	{
		if (data.Count > 0 && !string.IsNullOrEmpty(data[0]))
		{
			_id = int.Parse(data[0]);
		}
		_key = data.Count > 1 ? data[1] : string.Empty;
		_displayName = data.Count > 2 ? data[2] : string.Empty;
		if (data.Count > 3 && !string.IsNullOrEmpty(data[3]))
		{
			_maxHp = int.Parse(data[3]);
		}
		if (data.Count > 4 && !string.IsNullOrEmpty(data[4]))
		{
			_attack = int.Parse(data[4]);
		}
		if (data.Count > 5 && !string.IsNullOrEmpty(data[5]))
		{
			_walkSpeed = float.Parse(data[5]);
		}
		if (data.Count > 6 && !string.IsNullOrEmpty(data[6]))
		{
			_runSpeed = float.Parse(data[6]);
		}
	}
}
