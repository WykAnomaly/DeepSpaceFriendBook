using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

public enum NightTraitSource
{
	Job,
	SideJob,
	Experience
}

internal sealed class NightTraitDef
{
	internal string Id;
	internal string NameKey;
	internal string DescriptionKey;
	internal string[] Jobs = Array.Empty<string>();
	internal string[] SideJobs = Array.Empty<string>();
	internal string[] Experiences = Array.Empty<string>();
	internal string[] Locations = Array.Empty<string>();
	internal string[] Factions = Array.Empty<string>();
	internal bool Generic;
	internal int CooldownDays;

	internal bool AllowsJob(string jobId)
	{
		return Contains(Jobs, jobId);
	}

	internal bool AllowsSideJob(string sideJobId)
	{
		return Contains(SideJobs, sideJobId);
	}

	internal bool AllowsExperience(string experienceId)
	{
		return Contains(Experiences, experienceId);
	}

	internal bool AllowsFaction(string faction)
	{
		return Contains(Factions, faction);
	}

	internal bool IsBlackMarketJobTrait
	{
		get
		{
			return Contains(Jobs, "thief") || Contains(Jobs, "pickpocket");
		}
	}

	private static bool Contains(string[] values, string value)
	{
		if (values == null || string.IsNullOrEmpty(value))
		{
			return false;
		}
		for (int i = 0; i < values.Length; i++)
		{
			if (string.Equals(values[i], value, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}
}

/// <summary>主模组里的特质数据层：生成、保存和索引特质；交易相关被动效果由 TradeTraits 汇总。</summary>
internal static class NightTraits
{
	// 换职业重抽第 1 槽的功能已实现，但当前默认不启用。
	internal static bool EnableJobTraitRerollOnJobChange = false;

	private const string FileName = "NightTraits.json";

	private const string BlackMarketJobTraitPool = "__black_market_job__";

	private const int GenericPoolWeight = 1;

	private const int FactionPoolWeight = 2;

	private const int JobPoolWeight = 4;

	private const string FoodBankSupplierJobId = "food_bank_supplier";

	private static readonly List<NightTraitDef> Defs = new List<NightTraitDef>();
	private static readonly Dictionary<string, NightTraitDef> ById = new Dictionary<string, NightTraitDef>(StringComparer.Ordinal);
	private static bool _loaded;

	internal static IReadOnlyList<NightTraitDef> AllDefs
	{
		get
		{
			EnsureLoaded();
			return Defs;
		}
	}

	internal static NightTraitDef GetDef(string id)
	{
		EnsureLoaded();
		if (!string.IsNullOrEmpty(id) && ById.TryGetValue(id, out NightTraitDef value))
		{
			return value;
		}
		return null;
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
			string path = Path.Combine(Const.ModFolder, FileName);
			if (!File.Exists(path))
			{
				Log.Warn("缺少 " + FileName + "：特质不会生成。");
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray traits = root["traits"] as JArray;
			if (traits == null)
			{
				Log.Warn(FileName + " 缺少 traits 数组。");
				return;
			}
			foreach (JToken token in traits)
			{
				if (!(token is JObject obj))
				{
					continue;
				}
				string id = obj.Value<string>("id") ?? "";
				if (string.IsNullOrEmpty(id) || ById.ContainsKey(id))
				{
					continue;
				}
				NightTraitDef def = new NightTraitDef
				{
					Id = id,
					NameKey = obj.Value<string>("name") ?? ("nighttrait." + id + ".name"),
					DescriptionKey = obj.Value<string>("description") ?? ("nighttrait." + id + ".desc"),
					Jobs = ReadArray(obj, "jobs"),
					SideJobs = ReadArray(obj, "sideJobs"),
					Experiences = ReadArray(obj, "experiences"),
					Locations = ReadArray(obj, "locations"),
					Factions = ReadArray(obj, "factions"),
					Generic = obj.Value<bool?>("generic") ?? false,
					CooldownDays = Math.Max(0, obj.Value<int?>("cooldownDays") ?? 0)
				};
				Defs.Add(def);
				ById[id] = def;
			}
			Log.Msg("特质已加载：" + Defs.Count + " 条（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("读取 " + FileName + " 失败：" + ex.Message);
		}
	}

	private static string[] ReadArray(JObject obj, string key)
	{
		JArray array = obj[key] as JArray;
		if (array == null)
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		foreach (JToken token in array)
		{
			string value = token?.Value<string>();
			if (!string.IsNullOrEmpty(value) && !list.Contains(value))
			{
				list.Add(value);
			}
		}
		return list.ToArray();
	}

	/// <summary>注册/替换外部模组提供的特质定义；不改写已有生成结果。</summary>
	internal static void RegisterDefinition(NightTraitDef def)
	{
		if (def == null || string.IsNullOrEmpty(def.Id))
		{
			return;
		}
		EnsureLoaded();
		NightTraitDef old = GetDef(def.Id);
		if (old != null)
		{
			Defs.Remove(old);
		}
		Defs.Add(def);
		ById[def.Id] = def;
	}

	internal static bool HasAny(Profile p)
	{
		if (p == null)
		{
			return false;
		}
		return !string.IsNullOrEmpty(p.nightJobTraitId) ||
			!string.IsNullOrEmpty(p.nightSideTraitId) ||
			!string.IsNullOrEmpty(p.nightExpTraitId);
	}

	internal static void Sync(Profile p)
	{
		if (p == null)
		{
			return;
		}
		EnsureLoaded();
		bool changed = false;
		// 第 1 槽：空槽只在好感上升或打开档案卡时解锁；已有词条在职业来源变化时重抽，但不会因好感下降或副业/经历变化被删。
		bool jobChanged = SyncJobSlot(p);
		changed |= jobChanged;
		changed |= SyncSlot(p, NightTraitSource.SideJob);
		changed |= SyncSlot(p, NightTraitSource.Experience);
		if (changed)
		{
			Registry.SaveMain();
			if (jobChanged)
			{
				Notebook.RefreshBook();
			}
		}
	}

	/// <summary>第 1 槽已有词条且职业来源变化时重抽；空槽不在这里解锁。</summary>
	private static bool SyncJobSlot(Profile p)
	{
		if (!EnableJobTraitRerollOnJobChange)
		{
			return false;
		}
		string sourceKey = p.jobId ?? "";
		GetSlot(p, NightTraitSource.Job, out string oldId, out _, out _, out string oldSource);
		if (string.IsNullOrEmpty(oldId) || string.IsNullOrEmpty(sourceKey) || string.Equals(oldSource, sourceKey, StringComparison.Ordinal))
		{
			return false;
		}
		NightTraitDef picked = PickJobTrait(p);
		if (picked == null)
		{
			return false;
		}
		int level = RollLevel();
		SetSlot(p, NightTraitSource.Job, picked.Id, level, 0, sourceKey);
		Log.Msg("第1槽职业变动重抽：" + p.displayName + " " + oldId + " → " + picked.Id + " Lv" + level);
		return true;
	}

	/// <summary>第 1 槽解锁只补空：已有词条不处理；好感未到 30 或尚未入档时不处理。职业来源变化时的重抽在 SyncJobSlot。</summary>
	internal static bool TryUnlockJobTrait(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.id) || p.favor < 30f || !string.IsNullOrEmpty(p.nightJobTraitId))
		{
			return false;
		}
		if (Registry.Get(p.id) != p)
		{
			return false;
		}
		EnsureLoaded();
		GetSlot(p, NightTraitSource.Job, out string id, out _, out _, out _);
		if (!string.IsNullOrEmpty(id))
		{
			return false;
		}
		NightTraitDef picked = PickJobTrait(p);
		if (picked == null)
		{
			return false;
		}
		int level = RollLevel();
		SetSlot(p, NightTraitSource.Job, picked.Id, level, 0, p.jobId ?? "");
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("第1槽解锁：" + p.displayName + " → " + picked.Id + " Lv" + level);
		return true;
	}

	private static List<NightTraitDef> FoodBankJobCandidates(Profile p, bool excludeHeld)
	{
		List<NightTraitDef> result = new List<NightTraitDef>();
		foreach (NightTraitDef def in Defs)
		{
			if (def.Generic || (def.Factions != null && def.Factions.Length > 0))
			{
				continue;
			}
			if (!def.AllowsJob(FoodBankSupplierJobId))
			{
				continue;
			}
			if (excludeHeld && p != null && HasTrait(p, def.Id))
			{
				continue;
			}
			result.Add(def);
		}
		return result;
	}

	private static NightTraitDef PickJobTrait(Profile p)
	{
		EnsureLoaded();
		if (p != null && string.Equals(p.jobId, FoodBankSupplierJobId, StringComparison.Ordinal))
		{
			// 粮站供应商的职业特质只从专属特质池中抽取，不与通用/阵营池混抽。
			List<NightTraitDef> restricted = FoodBankJobCandidates(p, excludeHeld: false);
			return restricted.Count > 0 ? restricted[RNG.GetRandomInt(0, restricted.Count - 1)] : null;
		}
		List<NightTraitDef> generic = new List<NightTraitDef>();
		List<NightTraitDef> faction = new List<NightTraitDef>();
		List<NightTraitDef> job = new List<NightTraitDef>();
		foreach (NightTraitDef def in Defs)
		{
			if (def.Generic)
			{
				generic.Add(def);
				continue;
			}
			if (def.Factions != null && def.Factions.Length > 0)
			{
				if (def.AllowsFaction(p.faction))
				{
					faction.Add(def);
				}
				continue;
			}
			if (def.AllowsJob(p.jobId))
			{
				job.Add(def);
			}
		}
		int totalWeight = ((generic.Count > 0) ? GenericPoolWeight : 0) + ((faction.Count > 0) ? FactionPoolWeight : 0) + ((job.Count > 0) ? JobPoolWeight : 0);
		if (totalWeight <= 0)
		{
			return null;
		}
		int roll = RNG.GetRandomInt(0, totalWeight - 1);
		List<NightTraitDef> chosen = null;
		if (generic.Count > 0)
		{
			if (roll < GenericPoolWeight)
			{
				chosen = generic;
			}
			else
			{
				roll -= GenericPoolWeight;
			}
		}
		if (chosen == null && faction.Count > 0)
		{
			if (roll < FactionPoolWeight)
			{
				chosen = faction;
			}
			else
			{
				roll -= FactionPoolWeight;
			}
		}
		if (chosen == null && job.Count > 0)
		{
			if (roll < JobPoolWeight)
			{
				chosen = job;
			}
			else
			{
				roll -= JobPoolWeight;
			}
		}
		if (chosen == null)
		{
			return null;
		}
		return chosen[RNG.GetRandomInt(0, chosen.Count - 1)];
	}

	private static bool SyncSlot(Profile p, NightTraitSource source)
	{
		// 第 1 槽由 SyncJobSlot 单独处理，这里只维护副业/经历槽。
		if (source == NightTraitSource.Job)
		{
			return false;
		}
		string sourceKey;
		bool unlocked;
		if (source == NightTraitSource.SideJob)
		{
			sourceKey = p.sideJobId ?? "";
			unlocked = p.sideRevealed && !string.IsNullOrEmpty(sourceKey);
		}
		else
		{
			sourceKey = p.experienceId ?? "";
			unlocked = p.expRevealed && !string.IsNullOrEmpty(sourceKey);
		}

		string oldId;
		string oldSource;
		int oldLevel;
		int oldExp;
		GetSlot(p, source, out oldId, out oldLevel, out oldExp, out oldSource);

		if (!unlocked)
		{
			if (string.IsNullOrEmpty(oldId) && string.IsNullOrEmpty(oldSource))
			{
				return false;
			}
			SetSlot(p, source, "", 0, 0, "");
			return true;
		}

		NightTraitDef current = GetDef(oldId);
		bool sourceChanged = !string.Equals(oldSource, sourceKey, StringComparison.Ordinal);
		bool valid = current != null && IsAllowed(current, source, sourceKey, p);
		if (!sourceChanged && valid)
		{
			return false;
		}

		NightTraitDef picked = PickSourceTrait(p, source, sourceKey);
		if (picked == null)
		{
			SetSlot(p, source, "", 0, 0, sourceKey);
			return sourceChanged || !string.IsNullOrEmpty(oldId);
		}
		SetSlot(p, source, picked.Id, RollLevel(), 0, sourceKey);
		return true;
	}

	private static NightTraitDef PickSourceTrait(Profile p, NightTraitSource source, string sourceKey)
	{
		List<NightTraitDef> candidates = Candidates(p, source, sourceKey);
		if (candidates.Count == 0)
		{
			return null;
		}
		// 义贼：优先抽当前没有的黑市职业特质。
		if (source == NightTraitSource.SideJob && sourceKey == "side.righteous_thief")
		{
			List<NightTraitDef> different = new List<NightTraitDef>();
			foreach (NightTraitDef candidate in candidates)
			{
				if (!HasTrait(p, candidate.Id))
				{
					different.Add(candidate);
				}
			}
			if (different.Count > 0)
			{
				candidates = different;
			}
		}
		return candidates[RNG.GetRandomInt(0, candidates.Count - 1)];
	}

	/// <summary>测试工具：重抽所有熟客当前已有特质的槽位；空槽不补，等级与经验重置。</summary>
	internal static int RerollAllTraits()
	{
		EnsureLoaded();
		int count = 0;
		foreach (Profile profile in Registry.All)
		{
			if (profile == null)
			{
				continue;
			}
			count += RerollExistingSlot(profile, NightTraitSource.Job, profile.jobId ?? "");
			count += RerollExistingSlot(profile, NightTraitSource.SideJob, profile.sideJobId ?? "");
			count += RerollExistingSlot(profile, NightTraitSource.Experience, profile.experienceId ?? "");
		}
		return count;
	}

	private static int RerollExistingSlot(Profile p, NightTraitSource source, string sourceKey)
	{
		GetSlot(p, source, out string oldId, out _, out _, out _);
		if (string.IsNullOrEmpty(oldId))
		{
			return 0;
		}
		NightTraitDef picked = ((source == NightTraitSource.Job) ? PickJobTrait(p) : PickSourceTrait(p, source, sourceKey));
		if (picked == null)
		{
			SetSlot(p, source, "", 0, 0, sourceKey);
			Log.Msg("测试重抽特质：" + p.displayName + " [" + TraitSourceName(source) + "] " + oldId + " → 无可用特质");
			return 0;
		}
		int level = RollLevel();
		SetSlot(p, source, picked.Id, level, 0, sourceKey);
		Log.Msg("测试重抽特质：" + p.displayName + " [" + TraitSourceName(source) + "] " + oldId + " → " + picked.Id + " Lv" + level);
		return 1;
	}

	private static string TraitSourceName(NightTraitSource source)
	{
		if (source == NightTraitSource.Job)
		{
			return "职业";
		}
		return (source == NightTraitSource.SideJob) ? "副业" : "经历";
	}

	private static bool IsAllowed(NightTraitDef def, NightTraitSource source, string sourceKey, Profile p)
	{
		if (source == NightTraitSource.Job)
		{
			return def.AllowsJob(sourceKey);
		}
		if (source == NightTraitSource.SideJob)
		{
			if (sourceKey == "side.righteous_thief")
			{
				return def.IsBlackMarketJobTrait;
			}
			return def.AllowsSideJob(sourceKey);
		}
		return def.AllowsExperience(sourceKey);
	}

	private static List<NightTraitDef> Candidates(Profile p, NightTraitSource source, string sourceKey)
	{
		List<NightTraitDef> list = new List<NightTraitDef>();
		foreach (NightTraitDef def in Defs)
		{
			if (IsAllowed(def, source, sourceKey, p))
			{
				list.Add(def);
			}
		}
		return list;
	}

	/// <summary>沙龙定向选择与随机重掷共用的候选池；排除该熟客当前三槽已有的特质。</summary>
	internal static List<NightTraitDef> SalonCandidates(Profile p, NightTraitSource source)
	{
		EnsureLoaded();
		List<NightTraitDef> result = new List<NightTraitDef>();
		if (p == null)
		{
			return result;
		}
		if (source == NightTraitSource.Job)
		{
			if (p != null && string.Equals(p.jobId, FoodBankSupplierJobId, StringComparison.Ordinal))
			{
				return FoodBankJobCandidates(p, excludeHeld: true);
			}
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (NightTraitDef def in Defs)
			{
				if (HasTrait(p, def.Id))
				{
					continue;
				}
				bool inPool = def.Generic || (def.Factions != null && def.Factions.Length > 0 && def.AllowsFaction(p.faction)) || ((def.Factions == null || def.Factions.Length == 0) && def.AllowsJob(p.jobId));
				if (inPool && seen.Add(def.Id))
				{
					result.Add(def);
				}
			}
			return result;
		}
		string sourceKey = source == NightTraitSource.SideJob ? (p.sideJobId ?? "") : (p.experienceId ?? "");
		foreach (NightTraitDef def in Candidates(p, source, sourceKey))
		{
			if (!HasTrait(p, def.Id))
			{
				result.Add(def);
			}
		}
		return result;
	}

	internal static bool TryRerollSalonTrait(Profile p, NightTraitSource source)
	{
		if (p == null)
		{
			return false;
		}
		EnsureLoaded();
		GetSlot(p, source, out string oldId, out int level, out int exp, out _);
		if (string.IsNullOrEmpty(oldId))
		{
			return false;
		}
		NightTraitDef oldDef = GetDef(oldId);
		if (oldDef == null)
		{
			return false;
		}
		NightTraitDef picked = PickSalonTrait(p, source);
		if (picked == null)
		{
			return false;
		}
		string sourceKey = CurrentSourceKey(p, source);
		SetSlot(p, source, picked.Id, level, exp, sourceKey);
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("沙龙重掷特质：" + p.displayName + " [" + TraitSourceName(source) + "] " + oldId + " → " + picked.Id + "（保留 Lv" + level + " / 经验 " + exp + "）");
		return true;
	}

	internal static bool TryChooseSalonTrait(Profile p, NightTraitSource source, string newId)
	{
		if (p == null || string.IsNullOrEmpty(newId))
		{
			return false;
		}
		EnsureLoaded();
		GetSlot(p, source, out string oldId, out int level, out int exp, out _);
		if (string.IsNullOrEmpty(oldId))
		{
			return false;
		}
		NightTraitDef oldDef = GetDef(oldId);
		NightTraitDef newDef = GetDef(newId);
		if (oldDef == null || newDef == null)
		{
			return false;
		}
		bool allowed = false;
		foreach (NightTraitDef candidate in SalonCandidates(p, source))
		{
			if (candidate != null && string.Equals(candidate.Id, newId, StringComparison.Ordinal))
			{
				allowed = true;
				break;
			}
		}
		if (!allowed)
		{
			return false;
		}
		string sourceKey = CurrentSourceKey(p, source);
		SetSlot(p, source, newId, level, exp, sourceKey);
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("沙龙自选特质：" + p.displayName + " [" + TraitSourceName(source) + "] " + oldId + " → " + newId + "（保留 Lv" + level + " / 经验 " + exp + "）");
		return true;
	}

	internal static bool TrySpendSalonTraitPoint(Profile p, NightTraitSource source)
	{
		if (p == null || p.salonTraitPoints <= 0)
		{
			return false;
		}
		EnsureLoaded();
		GetSlot(p, source, out string id, out int level, out int exp, out string sourceKey);
		NightTraitDef def = GetDef(id);
		if (def == null)
		{
			return false;
		}
		if (level < 1)
		{
			level = 1;
		}
		if (level >= 3)
		{
			return false;
		}
		exp++;
		int need = level == 1 ? 3 : 7;
		if (exp >= need)
		{
			exp = 0;
			level++;
		}
		if (level >= 3)
		{
			level = 3;
			exp = 0;
		}
		SetSlot(p, source, id, level, exp, sourceKey);
		p.salonTraitPoints = Math.Max(0, p.salonTraitPoints - 1);
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("沙龙特质点：" + p.displayName + " " + id + " Lv" + level + " (" + exp + "/" + RequiredForDisplay(level) + ")");
		return true;
	}

	private static string CurrentSourceKey(Profile p, NightTraitSource source)
	{
		if (source == NightTraitSource.Job)
		{
			return p.jobId ?? "";
		}
		return source == NightTraitSource.SideJob ? (p.sideJobId ?? "") : (p.experienceId ?? "");
	}

	private static NightTraitDef PickSalonTrait(Profile p, NightTraitSource source)
	{
		if (source == NightTraitSource.Job)
		{
			if (p != null && string.Equals(p.jobId, FoodBankSupplierJobId, StringComparison.Ordinal))
			{
				List<NightTraitDef> restricted = FoodBankJobCandidates(p, excludeHeld: true);
				return restricted.Count > 0 ? restricted[RNG.GetRandomInt(0, restricted.Count - 1)] : null;
			}
			List<NightTraitDef> generic = new List<NightTraitDef>();
			List<NightTraitDef> faction = new List<NightTraitDef>();
			List<NightTraitDef> job = new List<NightTraitDef>();
			foreach (NightTraitDef def in Defs)
			{
				if (HasTrait(p, def.Id))
				{
					continue;
				}
				if (def.Generic)
				{
					generic.Add(def);
					continue;
				}
				if (def.Factions != null && def.Factions.Length > 0)
				{
					if (def.AllowsFaction(p.faction))
					{
						faction.Add(def);
					}
					continue;
				}
				if (def.AllowsJob(p.jobId))
				{
					job.Add(def);
				}
			}
			return PickFromWeightedPools(generic, faction, job);
		}
		List<NightTraitDef> candidates = SalonCandidates(p, source);
		if (candidates.Count == 0)
		{
			return null;
		}
		return candidates[RNG.GetRandomInt(0, candidates.Count - 1)];
	}

	private static NightTraitDef PickFromWeightedPools(List<NightTraitDef> generic, List<NightTraitDef> faction, List<NightTraitDef> job)
	{
		int totalWeight = ((generic.Count > 0) ? GenericPoolWeight : 0) + ((faction.Count > 0) ? FactionPoolWeight : 0) + ((job.Count > 0) ? JobPoolWeight : 0);
		if (totalWeight <= 0)
		{
			return null;
		}
		int roll = RNG.GetRandomInt(0, totalWeight - 1);
		List<NightTraitDef> chosen = null;
		if (generic.Count > 0)
		{
			if (roll < GenericPoolWeight)
			{
				chosen = generic;
			}
			else
			{
				roll -= GenericPoolWeight;
			}
		}
		if (chosen == null && faction.Count > 0)
		{
			if (roll < FactionPoolWeight)
			{
				chosen = faction;
			}
			else
			{
				roll -= FactionPoolWeight;
			}
		}
		if (chosen == null && job.Count > 0)
		{
			if (roll < JobPoolWeight)
			{
				chosen = job;
			}
			else
			{
				roll -= JobPoolWeight;
			}
		}
		return chosen == null ? null : chosen[RNG.GetRandomInt(0, chosen.Count - 1)];
	}

	private static bool HasTrait(Profile p, string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		return p.nightJobTraitId == id || p.nightSideTraitId == id || p.nightExpTraitId == id;
	}

	private static int RollLevel()
	{
		int roll = RNG.GetRandomInt(0, 9);
		if (roll < 6)
		{
			return 1;
		}
		if (roll < 9)
		{
			return 2;
		}
		return 3;
	}

	internal static bool TryAddExperience(Profile p, NightTraitSource source, int amount)
	{
		if (p == null || amount <= 0)
		{
			return false;
		}
		EnsureLoaded();
		string id;
		int level;
		int exp;
		string sourceKey;
		GetSlot(p, source, out id, out level, out exp, out sourceKey);
		NightTraitDef def = GetDef(id);
		if (def == null)
		{
			return false;
		}
		if (def.Locations == null || def.Locations.Length == 0)
		{
			return false;
		}
		if (level < 1)
		{
			level = 1;
		}
		if (level >= 3)
		{
			SetSlot(p, source, id, 3, 0, sourceKey);
			return false;
		}
		exp += amount;
		int need = level == 1 ? 3 : 7;
		if (exp >= need)
		{
			exp = 0;
			level++;
		}
		if (level >= 3)
		{
			level = 3;
			exp = 0;
		}
		SetSlot(p, source, id, level, exp, sourceKey);
		Registry.SaveMain();
		Notebook.RefreshBook();
		Log.Msg("特质经验：" + p.displayName + " " + def.Id + " Lv" + level + " (" + exp + "/" + RequiredForDisplay(level) + ")");
		return true;
	}

	internal static void GetSlot(Profile p, NightTraitSource source, out string id, out int level, out int exp, out string sourceKey)
	{
		if (p == null)
		{
			id = "";
			level = 0;
			exp = 0;
			sourceKey = "";
			return;
		}
		if (source == NightTraitSource.Job)
		{
			id = p.nightJobTraitId;
			level = p.nightJobTraitLevel;
			exp = p.nightJobTraitExp;
			sourceKey = p.nightJobTraitSource;
		}
		else if (source == NightTraitSource.SideJob)
		{
			id = p.nightSideTraitId;
			level = p.nightSideTraitLevel;
			exp = p.nightSideTraitExp;
			sourceKey = p.nightSideTraitSource;
		}
		else
		{
			id = p.nightExpTraitId;
			level = p.nightExpTraitLevel;
			exp = p.nightExpTraitExp;
			sourceKey = p.nightExpTraitSource;
		}
		id = id ?? "";
		sourceKey = sourceKey ?? "";
	}

	internal static void SetSlot(Profile p, NightTraitSource source, string id, int level, int exp, string sourceKey)
	{
		if (p == null)
		{
			return;
		}
		if (source == NightTraitSource.Job)
		{
			p.nightJobTraitId = id ?? "";
			p.nightJobTraitLevel = level;
			p.nightJobTraitExp = exp;
			p.nightJobTraitSource = sourceKey ?? "";
		}
		else if (source == NightTraitSource.SideJob)
		{
			p.nightSideTraitId = id ?? "";
			p.nightSideTraitLevel = level;
			p.nightSideTraitExp = exp;
			p.nightSideTraitSource = sourceKey ?? "";
		}
		else
		{
			p.nightExpTraitId = id ?? "";
			p.nightExpTraitLevel = level;
			p.nightExpTraitExp = exp;
			p.nightExpTraitSource = sourceKey ?? "";
		}
	}

	internal static int RequiredForLevel(int level)
	{
		return level <= 1 ? 3 : 7;
	}

	internal static int RequiredForDisplay(int level)
	{
		return level >= 3 ? 7 : RequiredForLevel(level);
	}

	internal static bool SetTrait(Profile p, NightTraitSource source, string id, int level)
	{
		if (p == null)
		{
			return false;
		}
		EnsureLoaded();
		GetSlot(p, source, out _, out _, out _, out string sourceKey);
		if (string.IsNullOrEmpty(sourceKey))
		{
			sourceKey = source == NightTraitSource.Job ? (p.jobId ?? "") : (source == NightTraitSource.SideJob ? (p.sideJobId ?? "") : (p.experienceId ?? ""));
		}
		if (string.IsNullOrEmpty(id))
		{
			SetSlot(p, source, "", 0, 0, sourceKey);
			Registry.SaveMain();
			return true;
		}
		if (GetDef(id) == null)
		{
			return false;
		}
		level = Math.Max(1, Math.Min(3, level));
		SetSlot(p, source, id, level, 0, sourceKey);
		Registry.SaveMain();
		return true;
	}

	internal static int CooldownDays(Profile p)
	{
		if (p == null)
		{
			return 0;
		}
		int max = 0;
		NightTraitSource[] sources = { NightTraitSource.Job, NightTraitSource.SideJob, NightTraitSource.Experience };
		foreach (NightTraitSource source in sources)
		{
			GetSlot(p, source, out string id, out _, out _, out _);
			NightTraitDef def = GetDef(id);
			if (def != null && def.CooldownDays > max)
			{
				max = def.CooldownDays;
			}
		}
		return max;
	}

	/// <summary>汇总所有未移除熟客全部来源的等级；同一 id 的每一份都相加，不做最高等级去重。</summary>
	internal static int TotalLevel(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return 0;
		}
		EnsureLoaded();
		Dictionary<string, int> levels = TotalLevels();
		return levels.TryGetValue(id, out int level) ? level : 0;
	}

	internal static Dictionary<string, int> TotalLevels()
	{
		Dictionary<string, int> levels = new Dictionary<string, int>(StringComparer.Ordinal);
		NightTraitSource[] sources = { NightTraitSource.Job, NightTraitSource.SideJob, NightTraitSource.Experience };
		foreach (Profile profile in Registry.All)
		{
			if (profile == null || profile.pendingRemoval)
			{
				continue;
			}
			foreach (NightTraitSource source in sources)
			{
				GetSlot(profile, source, out string id, out int level, out _, out _);
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}
				level = Math.Max(1, Math.Min(3, level));
				levels.TryGetValue(id, out int total);
				levels[id] = total + level;
			}
		}
		return levels;
	}

	internal static string DisplayLine(Profile p, NightTraitSource source)
	{
		GetSlot(p, source, out string id, out int level, out int exp, out _);
		if (string.IsNullOrEmpty(id))
		{
			return "";
		}
		NightTraitDef def = GetDef(id);
		if (def == null)
		{
			return id;
		}
		string name = L10n.T(def.NameKey);
		string roman = Roman(level);
		string progress = level >= 3 ? "7/7" : (exp + "/" + RequiredForDisplay(level));
		return L10n.F("ui.dossier.night_trait_line", name, roman, progress);
	}

	internal static string DescriptionOf(Profile p, NightTraitSource source)
	{
		GetSlot(p, source, out string id, out int level, out _, out _);
		NightTraitDef def = GetDef(id);
		if (def == null)
		{
			return "";
		}
		string text = L10n.T(def.DescriptionKey);
		return TraitText.Format(text, level);
	}

	private static string Roman(int level)
	{
		switch (level)
		{
		case 1:
			return "I";
		case 2:
			return "II";
		default:
			return level >= 3 ? "III" : "-";
		}
	}
}
