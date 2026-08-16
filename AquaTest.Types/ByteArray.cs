using System.Collections.Generic;

namespace AquaTest.Types;

internal class ByteArray
{
	private List<byte> list = new List<byte>();

	public byte[] array => list.ToArray();

	public ByteArray()
	{
		list = new List<byte>();
	}

	public ByteArray(int size)
	{
		list = new List<byte>(size);
	}

	public void Clear()
	{
		list = new List<byte>();
	}

	public void Add(byte item)
	{
		list.Add(item);
	}

	public void Add(byte[] items)
	{
		list.AddRange(items);
	}
}
