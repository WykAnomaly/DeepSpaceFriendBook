using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 呼叫下一位顾客时的替换刷新：按 Mod 设置的概率先判定，命中后才查缓存原型表。
/// 每个熟客的可替换原型表按职业/副业/经历/阵营签名懒重建，不写入存档。
/// </summary>
internal static class Replacement
{
	private sealed class CacheEntry
	{
		internal string Signature;
		internal Dictionary<string, int> Prototypes;
	}

	private sealed class Candidate
	{
		internal Profile profile;
		internal int roleWeight;
	}

	private static readonly Dictionary<string, CacheEntry> Cache = new Dictionary<string, CacheEntry>(StringComparer.Ordinal);

	private const string StateKey = "replacement_v1";

	private static int _loadedDay = -1;

	private static int _usedToday;

	internal static void LoadState()
	{
		_loadedDay = Registry.Day();
		_usedToday = 0;
		try
		{
			string data = ModHelper.GetModData(Const.ModId, StateKey);
			if (!string.IsNullOrEmpty(data))
			{
				int day = Json.Int(data, "day", -1);
				if (day == _loadedDay)
				{
					_usedToday = Math.Max(0, Math.Min(99, Json.Int(data, "used", 0)));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取替换到店计数失败：" + ex.Message);
		}
	}

	internal static void ResetState()
	{
		_loadedDay = Registry.Day();
		_usedToday = 0;
		SaveState();
	}

	private static void EnsureDay()
	{
		int today = Registry.Day();
		if (_loadedDay == today)
		{
			return;
		}
		_loadedDay = today;
		_usedToday = 0;
	}

	private static void SaveState()
	{
		try
		{
			ModHelper.SetModData(Const.ModId, StateKey, "{\"day\":" + _loadedDay + ",\"used\":" + _usedToday + "}");
		}
		catch (Exception ex)
		{
			Log.Warn("保存替换到店计数失败：" + ex.Message);
		}
	}

	internal static void ClearCache()
	{
		Cache.Clear();
	}

	internal static bool TryReplace(StoreClient npc, bool force = false)
	{
		try
		{
			if (npc == null || string.IsNullOrEmpty(npc.identifier) || npc.identifier.StartsWith("rr_", StringComparison.Ordinal) || npc.identifier.StartsWith("dsfb_c_", StringComparison.Ordinal) || npc.identifier.StartsWith("DSFB_", StringComparison.Ordinal))
			{
				return false;
			}
			if (ActiveVisits.Get(npc) != null)
			{
				return false;
			}
			if (!force)
			{
				EnsureDay();
				int limit = Settings.ReplacementDailyLimit;
				if (limit > 0 && _usedToday >= limit)
				{
					return false;
				}
			}
			if (!force && !RNG.Roll(Settings.ReplacementChance))
			{
				return false;
			}
			int day = Registry.Day();
			List<Candidate> list = new List<Candidate>();
			foreach (Profile profile in Registry.All)
			{
				if (profile == null || string.IsNullOrEmpty(profile.id) || profile.trades < 1 || profile.lastVisitDay == day || IsPresent(profile))
				{
					continue;
				}
				Jobs.EnsureJob(profile);
				Dictionary<string, int> prototypes = GetPrototypes(profile);
				if (!prototypes.TryGetValue(npc.identifier, out var roleWeight))
				{
					continue;
				}
				list.Add(new Candidate { profile = profile, roleWeight = roleWeight });
			}
			if (list.Count == 0)
			{
				return false;
			}
			int total = 0;
			foreach (Candidate candidate in list)
			{
				total += Favor.Weight(candidate.profile, candidate.roleWeight);
			}
			if (total <= 0)
			{
				return false;
			}
			int roll = RNG.GetRandomInt(0, total - 1);
			Candidate chosen = list[list.Count - 1];
			foreach (Candidate candidate in list)
			{
				roll -= Favor.Weight(candidate.profile, candidate.roleWeight);
				if (roll < 0)
				{
					chosen = candidate;
					break;
				}
			}
			Arrival.AdoptReplacement(npc, chosen.profile);
			Favor.OnVisit(chosen.profile);
			if (!force)
			{
				_usedToday++;
				SaveState();
			}
			int currentLimit = Settings.ReplacementDailyLimit;
			string countSuffix = force ? "，强制" : (currentLimit > 0 ? ("，今日 " + _usedToday + "/" + currentLimit) : ("，今日 " + _usedToday + "（不限）"));
			Log.Msg("替换刷新：" + chosen.profile.displayName + " → " + npc.identifier + "（角色系数 " + chosen.roleWeight + countSuffix + "）");
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("替换刷新失败：" + ex.Message);
			return false;
		}
	}

	private static Dictionary<string, int> GetPrototypes(Profile profile)
	{
		string signature = BuildSignature(profile);
		if (Cache.TryGetValue(profile.id, out var entry) && entry.Signature == signature)
		{
			return entry.Prototypes;
		}
		Dictionary<string, int> prototypes = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (string id in Jobs.Prototypes(profile.jobId))
		{
			AddPrototype(prototypes, profile, id, 3);
		}
		if (profile.sideRevealed)
		{
			TraitDef side = Traits.Get(profile.sideJobId);
			if (side != null && !Traits.IsNonVanilla(side.Id) && !string.IsNullOrEmpty(side.TemplateId))
			{
				AddPrototype(prototypes, profile, side.TemplateId, 2);
			}
		}
		if (profile.expRevealed)
		{
			TraitDef exp = Traits.Get(profile.experienceId);
			if (exp != null && !Traits.IsNonVanilla(exp.Id) && !string.IsNullOrEmpty(exp.TemplateId))
			{
				AddPrototype(prototypes, profile, exp.TemplateId, 1);
			}
		}
		if (profile.sideRevealed)
		{
			foreach (string id in CustomPrototypes.ReplacementPrototypes(profile.sideJobId))
			{
				AddPrototype(prototypes, profile, id, 2);
			}
		}
		if (profile.expRevealed)
		{
			foreach (string id in CustomPrototypes.ReplacementPrototypes(profile.experienceId))
			{
				AddPrototype(prototypes, profile, id, 1);
			}
		}
		foreach (string id2 in Jobs.ReplacementPrototypes(profile.jobId))
		{
			AddPrototype(prototypes, profile, id2, 1);
		}
		Cache[profile.id] = new CacheEntry { Signature = signature, Prototypes = prototypes };
		return prototypes;
	}

	private static void AddPrototype(Dictionary<string, int> prototypes, Profile profile, string id, int weight)
	{
		if (string.IsNullOrEmpty(id) || prototypes.ContainsKey(id) || profile == null)
		{
			return;
		}
		if (!string.Equals(FactionOfPrototype(id), profile.faction, StringComparison.Ordinal))
		{
			return;
		}
		prototypes[id] = weight;
	}

	private static string FactionOfPrototype(string id)
	{
		try
		{
			return StoreClientListDict.CreateStoreClient(id)?.clientFaction ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static string BuildSignature(Profile profile)
	{
		return (profile.faction ?? "") + "|" + (profile.jobId ?? "") + "|" + (profile.sideJobId ?? "") + "|" + (profile.sideRevealed ? "1" : "0") + "|" + (profile.experienceId ?? "") + "|" + (profile.expRevealed ? "1" : "0");
	}

	private static bool IsPresent(Profile profile)
	{
		try
		{
			StoreClientManager manager = PlayerStore.Instance?.storeClientManager;
			if (manager?.clientStack != null)
			{
				foreach (StoreClient client in manager.clientStack)
				{
					if (client != null && client.displayName == profile.displayName)
					{
						return true;
					}
				}
			}
			StoreClient current = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
			return current != null && current.displayName == profile.displayName;
		}
		catch
		{
			return false;
		}
	}
}
