using System.Collections.Generic;

namespace DeepSpaceFriendBook;

internal static class ActiveVisits
{
	private static readonly Dictionary<StoreClient, Profile> Map = new Dictionary<StoreClient, Profile>();

	internal static void Bind(StoreClient client, Profile p)
	{
		if (client != null && p != null)
		{
			Map[client] = p;
			// 词条到店（如副业/经历）没有走 Adopt，也必须挂上委托单柜台回调。
			CommissionSystem.AttachCounterHandler(client, p);
		}
	}

	internal static Profile Get(StoreClient client)
	{
		if (client == null)
		{
			return null;
		}
		if (!Map.TryGetValue(client, out var value))
		{
			return null;
		}
		return value;
	}

	internal static void Unbind(StoreClient client)
	{
		if (client != null)
		{
			Map.Remove(client);
		}
	}

	internal static void Clear()
	{
		Map.Clear();
	}
}
