using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace DeepSpaceFriendBook;

/// <summary>职业：主业原型 + 独立的替换刷新原型列表；支持 inherits 并集继承。</summary>
internal static class Jobs
{
	internal sealed class JobDef
	{
		internal string Id;

		internal string[] Prototypes;

		internal string[] ReplacementPrototypes;

		internal string Inherits;

		internal bool CanActiveRefresh;

		internal JobDef(string id, params string[] prototypes)
		{
			Id = id;
			Prototypes = prototypes;
			ReplacementPrototypes = new string[0];
			Inherits = "";
			CanActiveRefresh = true;
		}
	}

	private const string F_LOWER = "FACTION_LOWER_LEVEL";
	private const string F_UPPER = "FACTION_UPPER_LEVEL";
	private const string F_SEC = "FACTION_SECURITY";
	private const string F_BM = "FACTION_BLACK_MARKET";
	private const string F_REV = "FACTION_REVOLUTION";

	private static readonly JobDef[] Defs = new JobDef[18]
	{
		new JobDef("scavenger", "scavGeneral", "scavHaul", "scavCrate", "scavInspectable", "scavengerHousehold"),
		new JobDef("poor", "scavBlood"),
		new JobDef("miner", "miner"),
		new JobDef("artisan_chemist", "rareLowerLevelChemist"),
		new JobDef("artisan_inventor", "lowerInventor"),
		new JobDef("artisan_farmer", "farmer_standard", "farmerMinor"),
		new JobDef("staff_nurse", "clinicNurse"),
		new JobDef("staff_doctor", "lowLevelDoctor", "nurseMinor2"),
		new JobDef("staff_pharmacist", "pharmacist"),
		new JobDef("staff_foreman", "foreman"),
		new JobDef("staff_expedition", "expeditionSupplier"),
		new JobDef("rich", "upperLowerVisitorLuxury", "upperLevelHedonist"),
		new JobDef("corporate_buyer", "corporateBuyer"),
		new JobDef("corporate_hospital", "hospitalAdmin"),
		new JobDef("corporate_pharma", "shadyPharma"),
		new JobDef("corporate_chef", "privateChef"),
		new JobDef("thief", "thief"),
		new JobDef("pickpocket", "pettyThief", "foodThief")
	};

	private static readonly Dictionary<string, JobDef> ById = BuildIndex();

	private static readonly Dictionary<string, JobDef> ExternalById = new Dictionary<string, JobDef>(StringComparer.Ordinal);

	private static readonly List<string> ExternalOrderIds = new List<string>();

	private static Dictionary<string, int> _listOrder;

	private static readonly Dictionary<string, string> ExternalFaction = new Dictionary<string, string>(StringComparer.Ordinal);

	private static bool _externalLoaded;

	internal static bool CanActiveRefresh(string jobId)
	{
		JobDef def = Find(jobId);
		return def == null || def.CanActiveRefresh;
	}

	internal static bool ApplyJobFaction(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.jobId))
		{
			return false;
		}
		string faction = FactionOf(p.jobId);
		if (string.IsNullOrEmpty(faction))
		{
			string fallback = string.IsNullOrEmpty(p.initialFaction) ? p.faction : p.initialFaction;
			if (string.IsNullOrEmpty(fallback) || fallback == p.faction)
			{
				return false;
			}
			p.faction = fallback;
			return true;
		}
		if (faction == p.faction)
		{
			return false;
		}
		p.faction = faction;
		return true;
	}

	internal static void NormalizeAllFactions()
	{
		bool changed = false;
		foreach (Profile profile in Registry.All)
		{
			if (ApplyJobFaction(profile))
			{
				changed = true;
			}
		}
		if (changed)
		{
			Registry.SaveMain();
		}
	}

	internal static bool IsNoJobFaction(string faction)
	{
		return faction == F_SEC || faction == F_REV;
	}

	internal static string Inherits(string jobId)
	{
		JobDef def = Find(jobId);
		return (def != null) ? (def.Inherits ?? "") : "";
	}

	internal static bool IsJobPrototype(string jobId, string prototypeId)
	{
		return Array.IndexOf(Prototypes(jobId), prototypeId) >= 0;
	}

	internal static string[] Prototypes(string jobId)
	{
		return ResolvePrototypes(jobId, false);
	}

	internal static string[] ReplacementPrototypes(string jobId)
	{
		return ResolvePrototypes(jobId, true);
	}

	private static string[] ResolvePrototypes(string jobId, bool replacement)
	{
		JobDef def = Find(jobId);
		if (def == null)
		{
			return new string[0];
		}
		List<string> list = new List<string>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		AddResolved(def, replacement, list, seen);
		return list.ToArray();
	}

	private static void AddResolved(JobDef def, bool replacement, List<string> list, HashSet<string> seen)
	{
		if (def == null || !seen.Add(def.Id))
		{
			return;
		}
		if (!string.IsNullOrEmpty(def.Inherits))
		{
			AddResolved(Find(def.Inherits), replacement, list, seen);
		}
		string[] array = replacement ? def.ReplacementPrototypes : def.Prototypes;
		if (array == null)
		{
			return;
		}
		foreach (string prototype in array)
		{
			if (!string.IsNullOrEmpty(prototype) && !list.Contains(prototype))
			{
				list.Add(prototype);
			}
		}
	}

	internal static string Name(string jobId)
	{
		return L10n.T("job." + jobId + ".name");
	}

	/// <summary>职业在职业原型列表中的顺序；未知职业排在最后。</summary>
	internal static int ListOrder(string jobId)
	{
		if (string.IsNullOrEmpty(jobId))
		{
			return int.MaxValue;
		}
		EnsureExternal();
		if (_listOrder == null)
		{
			Dictionary<string, int> order = new Dictionary<string, int>(StringComparer.Ordinal);
			int index = 0;
			foreach (JobDef def in AllJobs())
			{
				if (def != null && !string.IsNullOrEmpty(def.Id) && !order.ContainsKey(def.Id))
				{
					order[def.Id] = index++;
				}
			}
			_listOrder = order;
		}
		return _listOrder.TryGetValue(jobId, out int value) ? value : int.MaxValue;
	}

	internal static void Assign(Profile p, StoreClient c)
	{
		if (p == null || c == null)
		{
			return;
		}
		if (string.IsNullOrEmpty(p.prototypeId))
		{
			p.prototypeId = c.identifier ?? "";
		}
		MigrateLegacyJob(p);
		if (!string.IsNullOrEmpty(p.jobId))
		{
			ApplyJobFaction(p);
			return;
		}
		string prototypeId = c.identifier ?? "";
		if (AssignFromTable(p, prototypeId))
		{
			return;
		}
		if (IsNoJobFaction(p.faction))
		{
			p.jobId = "unemployed";
			p.jobPrototypeId = "";
			ApplyJobFaction(p);
			return;
		}
		JobDef jobDef = RandomJob(p.faction);
		if (jobDef == null)
		{
			p.jobId = "unemployed";
			p.jobPrototypeId = "";
			ApplyJobFaction(p);
			return;
		}
		p.jobId = jobDef.Id;
		p.jobPrototypeId = jobDef.Prototypes[RNG.GetRandomInt(0, jobDef.Prototypes.Length - 1)];
		ApplyJobFaction(p);
	}

	/// <summary>委托结果更换职业：保留姓名/立绘/副业/经历，刷新对应主业与阵营。</summary>
	internal static void ChangeJob(Profile p, string jobId)
	{
		if (p == null || string.IsNullOrEmpty(jobId))
		{
			return;
		}
		EnsureExternal();
		string[] prototypes = Prototypes(jobId);
		if (prototypes == null || prototypes.Length == 0)
		{
			prototypes = ReplacementPrototypes(jobId);
		}
		p.jobId = jobId;
		p.jobPrototypeId = (prototypes != null && prototypes.Length > 0) ? prototypes[0] : "";
		ApplyJobFaction(p);
		Traits.AssignMissing();
		Traits.Refresh(p);
	}

	internal static void EnsureJob(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.prototypeId))
		{
			return;
		}
		MigrateLegacyJob(p);
		if (!string.IsNullOrEmpty(p.jobId))
		{
			ApplyJobFaction(p);
			return;
		}
		if (AssignFromTable(p, p.prototypeId))
		{
			return;
		}
		ApplyJobFaction(p);
	}

	private static void MigrateLegacyJob(Profile p)
	{
		if (p == null || p.jobId != "corporate")
		{
			return;
		}
		switch (p.jobPrototypeId)
		{
		case "corporateBuyer":
			p.jobId = "corporate_buyer";
			break;
		case "hospitalAdmin":
			p.jobId = "corporate_hospital";
			break;
		case "shadyPharma":
			p.jobId = "corporate_pharma";
			break;
		case "privateChef":
			p.jobId = "corporate_chef";
			break;
		default:
			p.jobId = "corporate_buyer";
			p.jobPrototypeId = "corporateBuyer";
			break;
		}
		ApplyJobFaction(p);
	}

	private static bool AssignFromTable(Profile p, string prototypeId)
	{
		if (p == null || string.IsNullOrEmpty(prototypeId))
		{
			return false;
		}
		List<string> jobs = PrototypeJobMap.JobsFor(prototypeId);
		if (jobs.Count == 0)
		{
			return false;
		}
		string jobId = jobs[RNG.GetRandomInt(0, jobs.Count - 1)];
		p.jobId = jobId;
		p.jobPrototypeId = "";
		ApplyJobFaction(p);
		if (jobId == "unemployed")
		{
			Log.Msg("职业转化：" + prototypeId + " → 无业");
			return true;
		}
		if (IsJobPrototype(jobId, prototypeId))
		{
			p.jobPrototypeId = prototypeId;
		}
		else
		{
			string[] prototypes = Prototypes(jobId);
			if (prototypes.Length > 0)
			{
				p.jobPrototypeId = prototypes[RNG.GetRandomInt(0, prototypes.Length - 1)];
			}
		}
		Log.Msg("职业转化：" + prototypeId + " → " + Name(jobId) + "（" + p.jobPrototypeId + "）");
		return true;
	}

	private static JobDef Find(string jobId)
	{
		if (string.IsNullOrEmpty(jobId))
		{
			return null;
		}
		EnsureExternal();
		if (ExternalById.TryGetValue(jobId, out var external))
		{
			return external;
		}
		return ById.TryGetValue(jobId, out var value) ? value : null;
	}

	private static IEnumerable<JobDef> AllJobs()
	{
		EnsureExternal();
		foreach (JobDef def in Defs)
		{
			if (!ExternalById.ContainsKey(def.Id))
			{
				yield return def;
			}
		}
		foreach (string id in ExternalOrderIds)
		{
			if (ExternalById.TryGetValue(id, out JobDef value))
			{
				yield return value;
			}
		}
	}

	private static void EnsureExternal()
	{
		if (_externalLoaded)
		{
			return;
		}
		_externalLoaded = true;
		try
		{
			string path = Path.Combine(Const.ModFolder, "JobPrototypes.json");
			if (!File.Exists(path))
			{
				Log.Warn("找不到职业原型文件：" + path);
				return;
			}
			JObject root = JObject.Parse(File.ReadAllText(path));
			JArray jobs = root["jobs"] as JArray;
			if (jobs == null)
			{
				return;
			}
			foreach (JToken token in jobs)
			{
				string id = token.Value<string>("id");
				if (string.IsNullOrEmpty(id))
				{
					continue;
				}
				string faction = token.Value<string>("faction") ?? "";
				List<string> prototypes = new List<string>();
				JArray array = token["prototypes"] as JArray;
				if (array != null)
				{
					foreach (JToken item in array)
					{
						string prototype = item.Value<string>();
						if (!string.IsNullOrEmpty(prototype))
						{
							prototypes.Add(prototype);
						}
					}
				}
				JobDef def = new JobDef(id, prototypes.ToArray())
				{
					Inherits = token.Value<string>("inherits") ?? "",
					ReplacementPrototypes = ReadStrings(token["replacementPrototypes"]),
					CanActiveRefresh = token.Value<bool?>("canActiveRefresh") ?? true
				};
				if (!ExternalById.ContainsKey(id))
				{
					ExternalOrderIds.Add(id);
				}
				ExternalById[id] = def;
				ExternalFaction[id] = faction;
			}
			Log.Msg("职业原型文件已加载：" + ExternalById.Count + " 个职业（" + path + "）");
		}
		catch (Exception ex)
		{
			Log.Warn("读取职业原型文件失败：" + ex.Message);
		}
	}

	private static string[] ReadStrings(JToken token)
	{
		if (!(token is JArray array))
		{
			return new string[0];
		}
		List<string> list = new List<string>();
		foreach (JToken item in array)
		{
			string text = item?.Value<string>();
			if (!string.IsNullOrEmpty(text))
			{
				list.Add(text);
			}
		}
		return list.ToArray();
	}

	private static JobDef RandomJob(string faction)
	{
		List<JobDef> list = new List<JobDef>();
		foreach (JobDef def in AllJobs())
		{
			if (FactionOf(def.Id) == faction && Prototypes(def.Id).Length > 0)
			{
				list.Add(def);
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		return list[RNG.GetRandomInt(0, list.Count - 1)];
	}

	private static string FactionOf(string jobId)
	{
		EnsureExternal();
		if (jobId != null && ExternalFaction.TryGetValue(jobId, out var external) && !string.IsNullOrEmpty(external))
		{
			return external;
		}
		switch (jobId)
		{
		case "rich":
		case "corporate_buyer":
		case "corporate_hospital":
		case "corporate_pharma":
		case "corporate_chef":
		case "corporate_stockpiler":
			return F_UPPER;
		case "thief":
		case "pickpocket":
			return F_BM;
		case "unemployed":
			return "";
		default:
			return F_LOWER;
		}
	}

	private static Dictionary<string, JobDef> BuildIndex()
	{
		Dictionary<string, JobDef> dictionary = new Dictionary<string, JobDef>(StringComparer.Ordinal);
		foreach (JobDef def in Defs)
		{
			dictionary[def.Id] = def;
		}
		return dictionary;
	}

}
