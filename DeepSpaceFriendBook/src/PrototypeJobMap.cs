using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 生客原型 -> 可转化职业映射，也是唯一的转化来源。文件：Mods/DeepSpaceFriendBook/PrototypeJobs.json
/// </summary>
internal static class PrototypeJobMap
{
	private static readonly Dictionary<string, List<string>> Map = new Dictionary<string, List<string>>(StringComparer.Ordinal);

	private static bool _loaded;

	internal static List<string> JobsFor(string prototypeId)
	{
		EnsureLoaded();
		if (!string.IsNullOrEmpty(prototypeId) && Map.TryGetValue(prototypeId, out var value))
		{
			return new List<string>(value);
		}
		return new List<string>();
	}

	internal static IEnumerable<string> AllPrototypes()
	{
		EnsureLoaded();
		return Map.Keys;
	}

	internal static void EnsureLoaded()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		try
		{
			string path = Path.Combine(Const.ModFolder, "PrototypeJobs.json");
			if (!File.Exists(path))
			{
				Log.Warn("找不到职业映射文件：" + path);
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JObject prototypes = root["prototypes"] as JObject;
			if (prototypes == null)
			{
				Log.Warn("职业映射缺少 prototypes 对象：" + path);
				return;
			}
			foreach (JProperty property in prototypes.Properties())
			{
				List<string> jobs = new List<string>();
				if (property.Value is JArray array)
				{
					foreach (JToken token in array)
					{
						string job = token.Value<string>();
						if (!string.IsNullOrEmpty(job) && !jobs.Contains(job))
						{
							jobs.Add(job);
						}
					}
				}
				if (jobs.Count > 0)
				{
					Map[property.Name] = jobs;
				}
			}
			Log.Msg("职业映射已加载：" + Map.Count + " 个原型（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("读取职业映射失败：" + ex.Message);
		}
	}
}
