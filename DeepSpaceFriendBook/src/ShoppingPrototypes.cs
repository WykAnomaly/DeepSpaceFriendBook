using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>日用品补购访问的模板池，默认从 Mod 文件夹的 ShoppingPrototypes.json 读取。</summary>
internal static class ShoppingPrototypes
{
	private static string[] _ids;

	internal static string RandomId()
	{
		EnsureLoaded();
		if (_ids == null || _ids.Length == 0)
		{
			return "spacerFood";
		}
		return _ids[RNG.GetRandomInt(0, _ids.Length - 1)];
	}

	private static void EnsureLoaded()
	{
		if (_ids != null)
		{
			return;
		}
		List<string> list = new List<string>();
		try
		{
			string path = Path.Combine(Const.ModFolder, "ShoppingPrototypes.json");
			if (File.Exists(path))
			{
				JObject root = JObject.Parse(File.ReadAllText(path));
				JArray array = root["prototypes"] as JArray;
				if (array != null)
				{
					foreach (JToken token in array)
					{
						string id = token?.Value<string>();
						if (!string.IsNullOrEmpty(id) && !list.Contains(id))
						{
							list.Add(id);
						}
					}
				}
			}
			if (list.Count == 0)
			{
				Log.Warn("ShoppingPrototypes.json 缺失或为空，使用默认日用品补购模板。");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取 ShoppingPrototypes.json 失败：" + ex.Message);
		}
		if (list.Count == 0)
		{
			list.Add("spacerFood");
			list.Add("spacerAmenityVariety");
		}
		_ids = list.ToArray();
	}
}
