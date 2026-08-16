namespace AquaTest.Entity;

public class FData
{
	private string _Address;

	private object _Value;

	public object Value
	{
		get
		{
			return _Value;
		}
		set
		{
			_Value = value;
		}
	}

	public string Address
	{
		get
		{
			return _Address;
		}
		set
		{
			_Address = value;
		}
	}

	public FData()
	{
	}

	public FData(string address, object value)
	{
		Address = address;
		Value = value;
	}
}
