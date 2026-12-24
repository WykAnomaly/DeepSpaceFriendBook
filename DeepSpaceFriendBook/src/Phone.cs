using System;
using System.Collections.Generic;

namespace DeepSpaceFriendBook;

/// <summary>
/// 熟客电话：一个号码一间店，菜单分「来坐坐 / 订货 / 没事」。
/// 号码占用原版 PhoneClientDict 的同一个空间，所以插入前查重、占用 900001+ 段、alias 打归属标记。
/// </summary>
internal static class Phone
{
	internal const string DialogKey = "DeepSpaceFriendBook.Regular";

	private const string MarkerPrefix = "rr_phone_";

	private const string RetiredPrefix = "rr_retired_";

	private const int NumberBase = 900001;

	private const int NumberMax = 999999;

	private static bool _registered;

	internal static void Register()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		try
		{
			if (!PhoneClientList.DialogFuncs.ContainsKey(DialogKey))
			{
				PhoneClientList.DialogFuncs[DialogKey] = BuildCallDialog;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("注册熟客电话对话失败：" + ex.Message);
		}
	}

	internal static void EnsureAll()
	{
		Register();
		CleanupStale();
		Registry.BeginBatch();
		try
		{
			foreach (Profile item in new List<Profile>(Registry.All))
			{
				if (item != null && item.trades > 0 && item.favor >= 30)
				{
					EnsureContact(item);
				}
			}
		}
		finally
		{
			Registry.EndBatch();
		}
	}

	internal static void RefreshContactNames()
	{
		try
		{
			Dictionary<long, StorePhoneClient> phoneClientDict = PlayerStore.Instance?.PhoneClientDict;
			if (phoneClientDict == null)
			{
				return;
			}
			foreach (KeyValuePair<long, StorePhoneClient> item in phoneClientDict)
			{
				StorePhoneClient client = item.Value;
				Profile profile = ProfileOf(client);
				if (profile != null && !string.IsNullOrEmpty(profile.displayName))
				{
					client.displayName = profile.displayName;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("刷新熟客电话姓名失败：" + ex.Message);
		}
	}

	internal static void EnsureContact(Profile p)
	{
		if (p == null || string.IsNullOrEmpty(p.id) || p.pendingRemoval || PlayerStore.Instance == null)
		{
			return;
		}
		try
		{
			Register();
			Dictionary<long, StorePhoneClient> phoneClientDict = PlayerStore.Instance.PhoneClientDict;
			if (phoneClientDict == null)
			{
				return;
			}
			string marker = MarkerPrefix + p.id;
			if (p.phoneNumber > 0 && phoneClientDict.TryGetValue(p.phoneNumber, out var value) && HasMarker(value, marker))
			{
				return;
			}
			int num = ((p.phoneNumber > 0) ? p.phoneNumber : 0);
			if (num <= 0 || (phoneClientDict.ContainsKey(num) && !HasMarker(phoneClientDict[num], marker)))
			{
				num = Allocate(phoneClientDict);
			}
			if (num <= 0)
			{
				Log.Warn("没有空闲电话号码可分配给 " + p.displayName);
				return;
			}
			StorePhoneClient storePhoneClient = new StorePhoneClient
			{
				displayName = p.displayName,
				locID = "",
				dialogFuncId = DialogKey,
				phoneState = StorePhoneClient.PhoneState.Regular,
				dialedBefore = true,
				cooldownDuration = 0
			};
			storePhoneClient.alias.Add(marker);
			phoneClientDict[num] = storePhoneClient;
			p.phoneNumber = num;
			Registry.SaveMain();
			Log.Msg("熟客电话：" + p.displayName + " → " + num);
		}
		catch (Exception ex)
		{
			Log.Warn("分配熟客电话失败：" + ex.Message);
		}
	}

	internal static void Retire(Profile p)
	{
		if (p == null || p.phoneNumber <= 0)
		{
			return;
		}
		try
		{
			Dictionary<long, StorePhoneClient> dict = PlayerStore.Instance?.PhoneClientDict;
			if (dict == null)
			{
				return;
			}
			long number = p.phoneNumber;
			StorePhoneClient client;
			if (!dict.TryGetValue(number, out client) || client == null)
			{
				client = new StorePhoneClient();
				dict[number] = client;
			}
			client.phoneState = StorePhoneClient.PhoneState.None;
			client.displayName = "";
			client.locID = "";
			client.dialogFuncId = "";
			client.cooldownDuration = 0;
			client.currentCooldown = 0;
			if (client.alias == null)
			{
				client.alias = new List<string>();
			}
			client.alias.Clear();
			client.alias.Add(RetiredPrefix + p.id);
			Log.Msg("熟客电话已废弃：" + p.displayName + " → " + number);
		}
		catch (Exception ex)
		{
			Log.Warn("废弃熟客电话失败：" + ex.Message);
		}
	}

	private static int Allocate(Dictionary<long, StorePhoneClient> dict)
	{
		for (int i = NumberBase; i <= NumberMax; i++)
		{
			if (!dict.ContainsKey(i))
			{
				return i;
			}
		}
		return 0;
	}

	private static bool HasMarker(StorePhoneClient c, string marker)
	{
		return c != null && c.alias != null && c.alias.Contains(marker);
	}

	internal static Profile ProfileOf(StorePhoneClient c)
	{
		if (c == null || c.alias == null)
		{
			return null;
		}
		foreach (string item in c.alias)
		{
			if (!string.IsNullOrEmpty(item) && item.StartsWith(MarkerPrefix, StringComparison.Ordinal))
			{
				return Registry.Get(item.Substring(MarkerPrefix.Length));
			}
		}
		return null;
	}

	private static void CleanupStale()
	{
		try
		{
			Dictionary<long, StorePhoneClient> phoneClientDict = PlayerStore.Instance?.PhoneClientDict;
			if (phoneClientDict == null)
			{
				return;
			}
			List<long> list = new List<long>();
			foreach (KeyValuePair<long, StorePhoneClient> item in phoneClientDict)
			{
				if (HasOurMarker(item.Value) && ProfileOf(item.Value) == null)
				{
					list.Add(item.Key);
				}
			}
			foreach (long item2 in list)
			{
				phoneClientDict.Remove(item2);
			}
			if (list.Count > 0)
			{
				Log.Msg("清理失效的熟客电话 " + list.Count + " 个");
			}
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("清理熟客电话失败：" + ex.Message);
			}
		}
	}

	private static bool HasOurMarker(StorePhoneClient c)
	{
		if (c?.alias == null)
		{
			return false;
		}
		foreach (string item in c.alias)
		{
			if (!string.IsNullOrEmpty(item) && item.StartsWith(MarkerPrefix, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	private static Dialogue Line(StorePhoneClient c, string text)
	{
		return new Dialogue().SetText(c.displayName, text);
	}

	private static Dialogue PlayerLine(string text)
	{
		return new Dialogue().SetText("PLAYER", text);
	}

	private static Dialogue End(Dialogue d)
	{
		return d.SetEndAction(delegate
		{
			try
			{
				PhoneUIManager.Instance.OnPhoneDialogEnd();
			}
			catch
			{
			}
		});
	}

	private static void Choice(Dialogue at, string label, Dialogue target, Action action)
	{
		at.AddChoice(DirectoryMaster.Item("$"), "", "", target, action);
	}

	private static Dialogue BuildCallDialog(StorePhoneClient contact)
	{
		Profile p = ProfileOf(contact);
		if (p == null)
		{
			return End(Line(contact, L10n.T("ui.c792fe46938a")));
		}
		EnsureContact(p);
		string text = (p.friend ? L10n.T("ui.8eac5003eb7f") : L10n.T("ui.39d859bf2a86"));
		Dialogue root = Line(contact, text);
		Dialogue menu = Line(contact, L10n.T("ui.b580d5d9b869"));
		root.SetNextDialogue(menu);

		if (p.friend)
		{
			Dialogue visitLine = PlayerLine(L10n.T("ui.d16b9bd3c982"));
			Dialogue visitReply = Line(contact, p.friend ? L10n.T("ui.c4fac58f9e17") : L10n.T("ui.168c46128ab3"));
			End(visitReply);
			visitLine.SetNextDialogue(visitReply);
			Choice(menu, "visit", visitLine, delegate
			{
				try
				{
					p.summonedDay = Registry.Day() + 1;
					Registry.SaveMain();
					Log.Msg("电话预约：" + p.displayName + " 明天到店");
				}
				catch (Exception ex)
				{
					Log.Warn("电话预约失败：" + ex.Message);
				}
			});
		}
		if (p.sideJobId == "side.investigator")
		{
			AddInvestigatorChoice(p, contact, menu);
		}


		Dialogue byeLine = PlayerLine(L10n.T("ui.b3f393b26aa4"));
		Dialogue byeReply = Line(contact, L10n.T("ui.eff0787263da"));
		End(byeReply);
		byeLine.SetNextDialogue(byeReply);
		Choice(menu, "bye", byeLine, null);

		if (PhoneUIManager.Instance.isQuickDialCall)
		{
			return menu;
		}
		return root;
	}

	private static void AddInvestigatorChoice(Profile p, StorePhoneClient contact, Dialogue at)
	{
		Dialogue line = PlayerLine(L10n.T("ui.e51c0d445903"));
		Dialogue reply = Line(contact, L10n.T("ui.fda8ab1418e4"));
		End(reply);
		line.SetNextDialogue(reply);
		Choice(at, "investigation", line, delegate
		{
			string text = DoInvestigation(p);
			reply.SetText(contact.displayName, text);
		});
	}

	internal static string DoInvestigation(Profile p)
	{
		try
		{
			int day = Registry.Day();
			if (p.lastInvestigationDay > 0 && day - p.lastInvestigationDay < 7)
			{
				return Lines.Get("phone.investigator.hot");
			}
			if (PlayerStore.Instance.GetCash() < 300)
			{
				return Lines.Get("phone.investigator.poor");
			}
			PlayerStore.Instance.PayMoney(300, playRegisterSound: true);
			PlayerStore.Instance.secData.evidenceLevel = Math.Max(0, PlayerStore.Instance.secData.evidenceLevel - 30);
			p.lastInvestigationDay = day;
			Registry.SaveMain();
			Log.Msg("调查员压进度：" + p.displayName + "（证据 -30，剩 " + PlayerStore.Instance.secData.evidenceLevel + "）");
			return Lines.Get("phone.investigator.ok");
		}
		catch (Exception ex)
		{
			Log.Error("调查员服务失败", ex);
			return Lines.Get("phone.investigator.error");
		}
	}

}
