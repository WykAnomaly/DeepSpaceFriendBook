using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>
/// 自定义副业/经历访问原型。数据来源：CustomPrototypes.json。
/// 原型 id 使用 DSFB_ 前缀；真正到店时再由 Arrival.Adopt 改成 dsfb_c_。
/// </summary>
internal static class CustomPrototypes
{
	private sealed class Definition
	{
		internal string TraitId;
		internal string Kind;
		internal string[] PrototypeIds;
		internal string NameZh;
		internal string NameEn;
		internal string[] ReplacementPrototypes;
	}

	private static readonly List<Definition> Definitions = new List<Definition>();

	private static readonly Dictionary<string, Definition> ByTrait = new Dictionary<string, Definition>(StringComparer.Ordinal);

	private static readonly Dictionary<string, Definition> ByPrototype = new Dictionary<string, Definition>(StringComparer.Ordinal);

	private static readonly HashSet<string> Registered = new HashSet<string>(StringComparer.Ordinal);

	private static bool _loaded;

	internal static string IdFor(string traitId)
	{
		EnsureLoaded();
		if (string.IsNullOrEmpty(traitId) || !ByTrait.TryGetValue(traitId, out var value) || value.PrototypeIds == null || value.PrototypeIds.Length == 0)
		{
			return "";
		}
		return value.PrototypeIds[0];
	}

	internal static string[] ReplacementPrototypes(string traitId)
	{
		EnsureLoaded();
		Definition def;
		if (string.IsNullOrEmpty(traitId) || !ByTrait.TryGetValue(traitId, out def) || def.ReplacementPrototypes == null)
		{
			return new string[0];
		}
		return (string[])def.ReplacementPrototypes.Clone();
	}

	internal static void Register()
	{
		try
		{
			EnsureLoaded();
			Dictionary<string, Func<StoreClient>> dict = StoreClientListDict.storeClientDict;
			if (dict == null)
			{
				return;
			}
			foreach (Definition def in Definitions)
			{
				foreach (string id in def.PrototypeIds)
				{
					if (dict.ContainsKey(id))
					{
						continue;
					}
					Registered.Add(id);
					string captured = id;
					dict[captured] = delegate
					{
						return CreateBase(captured);
					};
				}
			}
			Log.Msg("自定义访问原型工厂已注册：" + Registered.Count + " 个");
		}
		catch (Exception ex)
		{
			Log.Warn("注册自定义访问原型工厂失败：" + ex.Message);
		}
	}

	internal static StoreClient CreateActor(string traitId)
	{
		EnsureLoaded();
		string id = "";
		if (!string.IsNullOrEmpty(traitId) && ByTrait.TryGetValue(traitId, out var definition) && definition.PrototypeIds != null && definition.PrototypeIds.Length > 0)
		{
			id = definition.PrototypeIds[RNG.GetRandomInt(0, definition.PrototypeIds.Length - 1)];
		}
		if (!string.IsNullOrEmpty(id))
		{
			try
			{
				StoreClient c = StoreClientListDict.CreateStoreClient(id);
				if (c != null)
				{
					return c;
				}
			}
			catch (Exception ex)
			{
				Log.Warn("构造自定义原型失败（" + id + "）：" + ex.Message);
			}
		}
		return CreateBase(!string.IsNullOrEmpty(id) ? id : "DSFB_UNKNOWN");
	}

	private static void EnsureLoaded()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		try
		{
			string path = Path.Combine(Const.ModFolder, "CustomPrototypes.json");
			if (!File.Exists(path))
			{
				Log.Error("找不到自定义访问原型文件：" + path);
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray traits = root["traits"] as JArray;
			if (traits == null)
			{
				Log.Error("自定义访问原型文件缺少 traits 数组：" + path);
				return;
			}
			foreach (JToken token in traits)
			{
				string traitId = token.Value<string>("traitId") ?? "";
				if (string.IsNullOrEmpty(traitId) || ByTrait.ContainsKey(traitId))
				{
					Log.Warn("自定义访问原型跳过无效/重复 traitId：" + traitId);
					continue;
				}
				string[] prototypeIds = ReadStrings(token["prototypeIds"]);
				if (prototypeIds.Length == 0)
				{
					prototypeIds = ReadStrings(token["prototypeId"]);
				}
				bool invalid = false;
				foreach (string prototypeId in prototypeIds)
				{
					if (!prototypeId.StartsWith("DSFB_", StringComparison.Ordinal) || ByPrototype.ContainsKey(prototypeId))
					{
						Log.Warn("自定义访问原型跳过无效/重复 prototypeId：" + prototypeId);
						invalid = true;
						break;
					}
				}
				if (invalid)
				{
					continue;
				}
				Definition def = new Definition
				{
					TraitId = traitId,
					Kind = token.Value<string>("kind") ?? "",
					PrototypeIds = prototypeIds,
					NameZh = token.Value<string>("nameZh") ?? traitId,
					NameEn = token.Value<string>("nameEn") ?? traitId,
					ReplacementPrototypes = ReadStrings(token["replacementPrototypes"])
				};
				Definitions.Add(def);
				ByTrait[traitId] = def;
				foreach (string prototypeId2 in prototypeIds)
				{
					ByPrototype[prototypeId2] = def;
				}
			}
			Log.Msg("自定义访问原型已加载：" + Definitions.Count + " 个（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Error("读取自定义访问原型失败：" + ex.Message);
		}
	}

	private static string[] ReadStrings(JToken token)
	{
		List<string> list = new List<string>();
		if (token is JArray array)
		{
			foreach (JToken item in array)
			{
				string text = item?.Value<string>();
				if (!string.IsNullOrEmpty(text) && !list.Contains(text))
				{
					list.Add(text);
				}
			}
		}
		else
		{
			string text2 = token?.Value<string>();
			if (!string.IsNullOrEmpty(text2))
			{
				list.Add(text2);
			}
		}
		return list.ToArray();
	}

	private static StoreClient CreateBase(string id)
	{
		StoreClient c = new StoreClient();
		c.identifier = id;
		c.displayName = id;
		c.realName = id;
		c.clientFaction = "FACTION_LOWER_LEVEL";
		c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
		c.nonShootable = false;
		try
		{
			c.sourceModId = Const.ModId;
		}
		catch
		{
		}
		try
		{
			c.AddBasicDialog();
			c.CompleteClientCreation();
		}
		catch (Exception ex)
		{
			Log.Warn("初始化自定义原型失败（" + id + "）：" + ex.Message);
		}
		return c;
	}
}
