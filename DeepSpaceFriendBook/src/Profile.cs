using System;
using System.Globalization;
using System.Text;

namespace DeepSpaceFriendBook;

internal class Profile
{
	public string id;

	public string displayName;

	// 生成名字时使用的姓名文化池 key；旧档没有记录时为空。
	public string nameCulture;

	public string spriteName;

	public bool female;

	public string faction;

	public string initialFaction;

	private float _favor;

	// 好感度上升时尝试补第 1 槽；读档直接写 _favor，不触发解锁。
	public float favor
	{
		get
		{
			return _favor;
		}
		set
		{
			if (value > _favor)
			{
				_favor = value;
				NightTraits.TryUnlockJobTrait(this);
			}
			else
			{
				_favor = value;
			}
		}
	}

	public int favorVisitSerial;

	public int lastTradeFavorVisit;

	public int persona;

	public bool addicted;

	public bool addictedShown;

	// 瘾君子经历连续“仅买两种注射器”的到店次数，0 表示计数未开启。
	public int addictStreak;

	public bool narcan;


	public int visits;

	public int trades;

	public int drugsGiven;

	public int drugsSold;

	public int identityChanges;

	public int lastIdentityChangeDay;


	public int lastVisitDay;

	public int lastTradeDay;

	public int lastOrderDay;

	public string lastItemName;


	public string prototypeId;

	public string jobId;

	public string jobPrototypeId;

	public string buyTags;

	public string intent;

	public int summonedDay;

	public bool pendingRemoval;

	public bool pendingGift;

	public int metDay;



	public bool drugVisit;

	public bool phoneVisit;

	public int bargainFailsThisVisit;

	public int visitDiscount;

	public bool visitToastShown;

	public bool budgetBoosted;

	public string experienceId;

	public string sideJobId;

	public bool expRevealed;

	public bool sideRevealed;

	public bool friend;

	public int phoneNumber;

	public int lastInvestigationDay;

	public int gracePoints;

	public int inviteDay;

	public bool invitePending;
	public string favoriteSongId;

	public bool favoriteSongKnown;

	public string nightJobTraitId;
	public int nightJobTraitLevel;
	public int nightJobTraitExp;
	public string nightJobTraitSource;
	public string nightSideTraitId;
	public int nightSideTraitLevel;
	public int nightSideTraitExp;
	public string nightSideTraitSource;
	public string nightExpTraitId;
	public int nightExpTraitLevel;
	public int nightExpTraitExp;
	public string nightExpTraitSource;
	public int nightInviteDay;
	public string nightInviteLocation;
	public bool nightInviteActive;
	public int nightInviteOrder;
	public int nightCooldownUntil;
	public int salonTraitPoints;

	private bool DerivedFemale
	{
		get
		{
			if (!female)
			{
				return IsFemaleSprite(spriteName);
			}
			return true;
		}
	}

	internal bool Female
	{
		get
		{
			if (Settings.ForceFemale)
			{
				return true;
			}
			if (Settings.ForceMale)
			{
				return false;
			}
			return DerivedFemale;
		}
	}

	internal bool IsRegular
	{
		get
		{
			if (trades >= 1)
			{
				return favor >= 30;
			}
			return false;
		}
	}

	internal static Profile Create(string spriteName, string faction)
	{
		return Create(spriteName, faction, null);
	}

	internal static Profile Create(string spriteName, string faction, string vanillaName)
	{
		return Create(spriteName, faction, vanillaName, null);
	}

	internal static Profile Create(string spriteName, string faction, string vanillaName, bool? genderOverride)
	{
		bool flag = genderOverride ?? IsFemaleSprite(spriteName);
		if (Settings.ForceFemale)
		{
			flag = true;
		}
		else if (Settings.ForceMale)
		{
			flag = false;
		}
		string value;
		string cultureKey = "";
		if (!Settings.ModNamePool && !Settings.CustomNamePool && !string.IsNullOrEmpty(vanillaName))
		{
			value = vanillaName;
		}
		else
		{
			value = Names.PickName(flag, faction, vanillaName, out cultureKey);
			if (string.IsNullOrEmpty(value))
			{
				Log.Once("name_pool_full_" + (flag ? "f" : "m"), "姓名池已排满（" + (flag ? "女" : "男") + "性可用名字用尽）：暂不生成新熟客，等有人去世 / 名字锁定到期后再补");
				return null;
			}
		}
		return new Profile
		{
			id = Guid.NewGuid().ToString("N").Substring(0, 12),
			displayName = value,
			nameCulture = cultureKey,
			spriteName = spriteName,
			female = flag,
			faction = faction,
			initialFaction = faction,
			favor = 0,
			favorVisitSerial = 0,
			lastTradeFavorVisit = -1,
			addicted = false,
			addictedShown = false,
			narcan = false,
			visits = 1,
			trades = 0,
			drugsGiven = 0,
			drugsSold = 0,
			identityChanges = 0,
			lastIdentityChangeDay = 0,
			lastVisitDay = 0,
			lastTradeDay = 0,
			lastItemName = "",
			prototypeId = "",
			buyTags = "",
			intent = "",
			summonedDay = 0,
			metDay = 0,
		};
	}

	internal static bool IsFemaleSprite(string spriteName)
	{
		if (string.IsNullOrEmpty(spriteName))
		{
			return false;
		}
		if (spriteName == "default")
		{
			return false;
		}
		string text = spriteName.ToLowerInvariant();
		if (!text.Contains("_f") && !text.Contains("female"))
		{
			return text.EndsWith("f");
		}
		return true;
	}

	internal string ToJson()
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		stringBuilder.Append('{');
		Append(stringBuilder, "id", id);
		stringBuilder.Append(',');
		Append(stringBuilder, "displayName", displayName);
		stringBuilder.Append(',');
		Append(stringBuilder, "nameCulture", nameCulture ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "spriteName", spriteName);
		stringBuilder.Append(',');
		stringBuilder.Append("\"female\":").Append(DerivedFemale ? "true" : "false").Append(',');
		Append(stringBuilder, "faction", faction);
		stringBuilder.Append(',');
		Append(stringBuilder, "initialFaction", initialFaction ?? faction ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"favor\":").Append(favor.ToString("R", CultureInfo.InvariantCulture)).Append(',');
		stringBuilder.Append("\"favorVisitSerial\":").Append(favorVisitSerial).Append(',');
		stringBuilder.Append("\"lastTradeFavorVisit\":").Append(lastTradeFavorVisit).Append(',');
		stringBuilder.Append("\"persona\":").Append(persona).Append(',');
		stringBuilder.Append("\"addicted\":").Append(addicted ? "true" : "false").Append(',');
		stringBuilder.Append("\"addictedShown\":").Append(addictedShown ? "true" : "false").Append(',');
		stringBuilder.Append("\"addictStreak\":").Append(addictStreak).Append(',');
		stringBuilder.Append("\"narcan\":").Append(narcan ? "true" : "false").Append(',');
		stringBuilder.Append("\"visits\":").Append(visits).Append(',');
		stringBuilder.Append("\"trades\":").Append(trades).Append(',');
		stringBuilder.Append("\"drugsGiven\":").Append(drugsGiven).Append(',');
		stringBuilder.Append("\"drugsSold\":").Append(drugsSold).Append(',');
		stringBuilder.Append("\"identityChanges\":").Append(identityChanges).Append(',');
		stringBuilder.Append("\"lastIdentityChangeDay\":").Append(lastIdentityChangeDay).Append(',');
		stringBuilder.Append("\"lastVisitDay\":").Append(lastVisitDay).Append(',');
		stringBuilder.Append("\"lastTradeDay\":").Append(lastTradeDay).Append(',');
		stringBuilder.Append("\"lastOrderDay\":").Append(lastOrderDay).Append(',');
		Append(stringBuilder, "lastItemName", lastItemName ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "prototypeId", prototypeId ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "jobId", jobId ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "jobPrototypeId", jobPrototypeId ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "buyTags", buyTags ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "intent", intent ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"summonedDay\":").Append(summonedDay).Append(',');
		stringBuilder.Append("\"pendingRemoval\":").Append(pendingRemoval ? "true" : "false").Append(',');
		stringBuilder.Append("\"pendingGift\":").Append(pendingGift ? "true" : "false").Append(',');
		stringBuilder.Append("\"metDay\":").Append(metDay).Append(',');
		Append(stringBuilder, "experienceId", experienceId ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "sideJobId", sideJobId ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"expRevealed\":").Append(expRevealed ? 1 : 0).Append(',');
		stringBuilder.Append("\"sideRevealed\":").Append(sideRevealed ? 1 : 0).Append(',');
		stringBuilder.Append("\"friend\":").Append(friend ? 1 : 0).Append(',');
		stringBuilder.Append("\"phoneNumber\":").Append(phoneNumber).Append(',');
		stringBuilder.Append("\"lastInvestigationDay\":").Append(lastInvestigationDay).Append(',');
		stringBuilder.Append("\"gracePoints\":").Append(gracePoints).Append(',');
		stringBuilder.Append("\"inviteDay\":").Append(inviteDay).Append(',');
		stringBuilder.Append("\"invitePending\":").Append(invitePending ? 1 : 0).Append(',');
		Append(stringBuilder, "favoriteSongId", favoriteSongId ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"favoriteSongKnown\":").Append(favoriteSongKnown ? 1 : 0).Append(',');
		Append(stringBuilder, "nightJobTraitId", nightJobTraitId ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"nightJobTraitLevel\":").Append(nightJobTraitLevel).Append(',');
		stringBuilder.Append("\"nightJobTraitExp\":").Append(nightJobTraitExp).Append(',');
		Append(stringBuilder, "nightJobTraitSource", nightJobTraitSource ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "nightSideTraitId", nightSideTraitId ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"nightSideTraitLevel\":").Append(nightSideTraitLevel).Append(',');
		stringBuilder.Append("\"nightSideTraitExp\":").Append(nightSideTraitExp).Append(',');
		Append(stringBuilder, "nightSideTraitSource", nightSideTraitSource ?? "");
		stringBuilder.Append(',');
		Append(stringBuilder, "nightExpTraitId", nightExpTraitId ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"nightExpTraitLevel\":").Append(nightExpTraitLevel).Append(',');
		stringBuilder.Append("\"nightExpTraitExp\":").Append(nightExpTraitExp).Append(',');
		Append(stringBuilder, "nightExpTraitSource", nightExpTraitSource ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"nightInviteDay\":").Append(nightInviteDay).Append(',');
		Append(stringBuilder, "nightInviteLocation", nightInviteLocation ?? "");
		stringBuilder.Append(',');
		stringBuilder.Append("\"nightInviteActive\":").Append(nightInviteActive ? 1 : 0).Append(',');
		stringBuilder.Append("\"nightInviteOrder\":").Append(nightInviteOrder).Append(',');
		stringBuilder.Append("\"nightCooldownUntil\":").Append(nightCooldownUntil).Append(',');
		stringBuilder.Append("\"salonTraitPoints\":").Append(salonTraitPoints);
		stringBuilder.Append('}');
		return stringBuilder.ToString();
	}

	internal static Profile FromJson(string json)
	{
		if (string.IsNullOrEmpty(json))
		{
			return null;
		}
		Profile profile = new Profile();
		profile.id = GetStr(json, "id");
		profile.displayName = GetStr(json, "displayName");
		profile.nameCulture = GetStr(json, "nameCulture");
		profile.spriteName = GetStr(json, "spriteName");
		profile.female = GetBool(json, "female");
		profile.faction = GetStr(json, "faction");
		profile.initialFaction = json.Contains("\"initialFaction\"") ? GetStr(json, "initialFaction") : profile.faction;
		profile._favor = GetFloat(json, "favor");
		profile.favorVisitSerial = GetInt(json, "favorVisitSerial");
		profile.lastTradeFavorVisit = (json.Contains("\"lastTradeFavorVisit\"") ? GetInt(json, "lastTradeFavorVisit") : -1);
		profile.persona = GetInt(json, "persona");
		profile.addicted = GetBool(json, "addicted");
		profile.addictedShown = (json.Contains("\"addictedShown\"") ? GetBool(json, "addictedShown") : profile.addicted);
		profile.addictStreak = GetInt(json, "addictStreak");
		profile.narcan = GetBool(json, "narcan");
		profile.visits = GetInt(json, "visits");
		profile.trades = GetInt(json, "trades");
		profile.drugsGiven = GetInt(json, "drugsGiven");
		profile.drugsSold = GetInt(json, "drugsSold");
		profile.identityChanges = GetInt(json, "identityChanges");
		profile.lastIdentityChangeDay = GetInt(json, "lastIdentityChangeDay");
		profile.lastVisitDay = GetInt(json, "lastVisitDay");
		profile.lastTradeDay = GetInt(json, "lastTradeDay");
		profile.lastOrderDay = GetInt(json, "lastOrderDay");
		profile.lastItemName = GetStr(json, "lastItemName");
		profile.prototypeId = GetStr(json, "prototypeId");
		profile.jobId = GetStr(json, "jobId");
		profile.jobPrototypeId = GetStr(json, "jobPrototypeId");
		profile.buyTags = GetStr(json, "buyTags");
		profile.intent = GetStr(json, "intent");
		profile.summonedDay = GetInt(json, "summonedDay");
		profile.pendingRemoval = GetBool(json, "pendingRemoval");
		profile.pendingGift = GetBool(json, "pendingGift");
		profile.metDay = GetInt(json, "metDay");
		profile.experienceId = GetStr(json, "experienceId");
		profile.sideJobId = GetStr(json, "sideJobId");
		profile.expRevealed = GetInt(json, "expRevealed") != 0;
		profile.sideRevealed = GetInt(json, "sideRevealed") != 0;
		profile.friend = GetInt(json, "friend") != 0;
		profile.phoneNumber = GetInt(json, "phoneNumber");
		profile.lastInvestigationDay = GetInt(json, "lastInvestigationDay");
		profile.gracePoints = (json.Contains("\"gracePoints\"") ? GetInt(json, "gracePoints") : GetInt(json, "giftPendingValue"));
		profile.inviteDay = GetInt(json, "inviteDay");
		profile.invitePending = GetInt(json, "invitePending") != 0;
		profile.favoriteSongId = GetStr(json, "favoriteSongId");
		profile.favoriteSongKnown = GetInt(json, "favoriteSongKnown") != 0;
		profile.nightJobTraitId = GetStr(json, "nightJobTraitId");
		profile.nightJobTraitLevel = GetInt(json, "nightJobTraitLevel");
		profile.nightJobTraitExp = GetInt(json, "nightJobTraitExp");
		profile.nightJobTraitSource = GetStr(json, "nightJobTraitSource");
		profile.nightSideTraitId = GetStr(json, "nightSideTraitId");
		profile.nightSideTraitLevel = GetInt(json, "nightSideTraitLevel");
		profile.nightSideTraitExp = GetInt(json, "nightSideTraitExp");
		profile.nightSideTraitSource = GetStr(json, "nightSideTraitSource");
		profile.nightExpTraitId = GetStr(json, "nightExpTraitId");
		profile.nightExpTraitLevel = GetInt(json, "nightExpTraitLevel");
		profile.nightExpTraitExp = GetInt(json, "nightExpTraitExp");
		profile.nightExpTraitSource = GetStr(json, "nightExpTraitSource");
		profile.nightInviteDay = GetInt(json, "nightInviteDay");
		profile.nightInviteLocation = GetStr(json, "nightInviteLocation");
		profile.nightInviteActive = GetInt(json, "nightInviteActive") != 0;
		profile.nightInviteOrder = GetInt(json, "nightInviteOrder");
		profile.nightCooldownUntil = GetInt(json, "nightCooldownUntil");
		profile.salonTraitPoints = json.Contains("\"salonTraitPoints\"") ? GetInt(json, "salonTraitPoints") : 0;
		if (profile.metDay <= 0 && profile.trades > 0)
		{
			profile.metDay = profile.lastTradeDay;
		}
		return profile;
	}

	private static void Append(StringBuilder sb, string key, string value)
	{
		sb.Append('"').Append(key).Append("\":\"")
			.Append(Escape(value ?? ""))
			.Append('"');
	}

	internal static string Escape(string s)
	{
		return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n")
			.Replace("\r", "");
	}

	private static string GetStr(string json, string key)
	{
		int num = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return "";
		}
		num = json.IndexOf(':', num + key.Length + 2);
		if (num < 0)
		{
			return "";
		}
		int num2 = json.IndexOf('"', num + 1);
		if (num2 < 0)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = num2 + 1; i < json.Length; i++)
		{
			char c = json[i];
			if (c == '\\' && i + 1 < json.Length)
			{
				char c2 = json[++i];
				if (c2 == 'n')
				{
					stringBuilder.Append('\n');
				}
				else
				{
					stringBuilder.Append(c2);
				}
			}
			else
			{
				if (c == '"')
				{
					break;
				}
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static float GetFloat(string json, string key)
	{
		int num = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return 0f;
		}
		num = json.IndexOf(':', num + key.Length + 2);
		if (num < 0)
		{
			return 0f;
		}
		int start = num + 1;
		while (start < json.Length && char.IsWhiteSpace(json[start]))
		{
			start++;
		}
		int end = start;
		while (end < json.Length)
		{
			char c = json[end];
			if (c == ',' || c == '}' || char.IsWhiteSpace(c))
			{
				break;
			}
			end++;
		}
		if (end <= start)
		{
			return 0f;
		}
		string text = json.Substring(start, end - start);
		return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0f;
	}

	private static int GetInt(string json, string key)
	{
		int num = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return 0;
		}
		num = json.IndexOf(':', num + key.Length + 2);
		if (num < 0)
		{
			return 0;
		}
		int num2 = 0;
		int num3 = 1;
		bool flag = false;
		for (int i = num + 1; i < json.Length; i++)
		{
			char c = json[i];
			switch (c)
			{
			case '-':
				num3 = -1;
				continue;
			default:
				if (!flag && c == ' ')
				{
					continue;
				}
				break;
			case '0':
			case '1':
			case '2':
			case '3':
			case '4':
			case '5':
			case '6':
			case '7':
			case '8':
			case '9':
				flag = true;
				num2 = num2 * 10 + (c - 48);
				continue;
			}
			break;
		}
		return num2 * num3;
	}

	private static bool GetBool(string json, string key)
	{
		int num = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
		if (num < 0)
		{
			return false;
		}
		if (json.IndexOf("true", num, StringComparison.Ordinal) >= 0)
		{
			return json.IndexOf("true", num, StringComparison.Ordinal) < num + key.Length + 30;
		}
		return false;
	}
}

