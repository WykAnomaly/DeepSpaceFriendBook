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
