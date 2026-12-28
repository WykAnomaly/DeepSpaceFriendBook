using System;
using System.Collections.Generic;
using System.Linq;

namespace DeepSpaceFriendBook;

/// <summary>把熟客电话注册到 PhoneDTMF；功能按键由 PhoneServices 统一注册。</summary>
internal static class PhoneDtmfBridge
{
	private const string Owner = "deep_space_friend_book";

	internal const string OrderRootKey = "3";

	private static bool _servicesRegistered;

	private const int MaxOrderKinds = 3;

	private sealed class OrderSession
	{
		internal List<SideJobTemplates.Template> Available;

		internal SideJobTemplates.Template Template;

		internal bool AwaitingSource;

		internal bool AwaitingConfirm;

		internal int PendingItem;

		internal List<Courier.OrderEntry> Lines = new List<Courier.OrderEntry>();

		internal int TotalQuantity()
		{
			int total = 0;
			foreach (Courier.OrderEntry line in Lines)
			{
				total += line.Quantity;
			}
			return total;
		}
	}

	private static readonly Dictionary<string, OrderSession> OrderSessions = new Dictionary<string, OrderSession>();

	internal static void Register()
	{
		try
		{
			RegisterServices();
			Type type = ModReflect.FindType("PhoneDTMF.DtmfApi");
			if (type == null)
			{
				Log.Warn("没有找到 PhoneDTMF，电话按键功能不可用。");
				return;
			}
			Func<StorePhoneClient, bool> filter = delegate(StorePhoneClient client)
			{
				return client != null && client.alias != null && client.alias.Any(a => a.StartsWith("rr_phone_", StringComparison.Ordinal));
			};
			Func<StorePhoneClient, Dialogue> create = delegate(StorePhoneClient client)
			{
				Profile profile = Phone.ProfileOf(client);
				if (profile == null)
				{
					Dialogue noAnswerLast;
					return Dlg.Chain(client != null ? client.displayName : "", new string[1] { Lines.Get("phone.noanswer") }, out noAnswerLast);
				}
				PhoneServices.Clear(profile);
				ClearOrderSession(profile);
				NightOuting.ResetPhoneState(profile);
				return new Dialogue().SetText(profile.displayName, Lines.Get("phone.greeting") + "\n" + PhoneServices.Menu(profile));
			};
			Action<StorePhoneClient, string> onCode = Handle;
			object result = ModReflect.CallStatic(type, "Register", Owner, filter, create, onCode);
			if (result is bool && !(bool)result)
			{
				Log.Warn("PhoneDTMF.Register 返回失败。");
				return;
			}
			Log.Msg("已注册电话服务：1 邀请 / 2 调查 / 3 订货 / 4 夜间外出");
		}
		catch (Exception ex)
		{
			Log.Warn("注册 PhoneDTMF 失败：" + ex.Message);
		}
	}

	private static void RegisterServices()
	{
		if (_servicesRegistered)
		{
			return;
		}
		_servicesRegistered = true;
		PhoneServices.Register(new PhoneServices.Service
		{
			Id = "invite",
			RootKey = "1",
			Label = L10n.T("ui.474cd25244c8"),
			Available = p => p != null && p.friend,
			OnInput = delegate(Profile p, string rest)
			{
				if (!string.IsNullOrEmpty(rest))
				{
					Invalid(p);
					return;
				}
				HandleInvite(p);
			}
		});
		PhoneServices.Register(new PhoneServices.Service
		{
			Id = "investigator",
			RootKey = "2",
			Label = L10n.T("ui.19862c6bab2b"),
			Available = p => p != null && p.sideRevealed && p.sideJobId == "side.investigator",
			OnInput = delegate(Profile p, string rest)
			{
				if (!string.IsNullOrEmpty(rest))
				{
					Invalid(p);
					return;
				}
				Reply(p, Phone.DoInvestigation(p), hangUp: true);
			}
		});
		PhoneServices.Register(new PhoneServices.Service
		{
			Id = "side_order",
			RootKey = OrderRootKey,
			Label = L10n.T("ui.51233c77d77c"),
			Available = p => p != null && SideJobTemplates.OrdersFor(p).Count > 0,
			OnInput = HandleOrder
		});
		PhoneServices.Register(new PhoneServices.Service
		{
			Id = "night_out",
			RootKey = "4",
			Label = L10n.T("ui.night.phone_label"),
			Available = p => p != null && p.favor >= 30,
			OnInput = delegate(Profile p, string rest)
			{
				NightOuting.HandlePhone(p, rest);
			},
			HandlesZero = p => NightOuting.PhoneHasMultiplePages()
		});
	}

	private static void Handle(StorePhoneClient client, string code)
	{
		try
		{
			Profile profile = Phone.ProfileOf(client);
			if (profile == null)
			{
				EndCall(null);
				return;
			}
			if (code == "0" && !PhoneServices.ActiveHandlesZero(profile))
			{
				ClearOrderSession(profile);
				EndCall(profile);
				return;
			}
			if (!PhoneServices.Dispatch(profile, code))
			{
				Invalid(profile);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("处理 DTMF 失败：" + ex.Message);
		}
	}

	private static void HandleInvite(Profile profile)
	{
		if (profile.inviteDay == Registry.Day())
		{
			Reply(profile, Lines.Get("phone.invite_late"), hangUp: true);
			return;
		}
		profile.inviteDay = Registry.Day();
		profile.invitePending = true;
		Registry.SaveMain();
		Gifts.TryQueueInvite(PlayerStore.Instance.storeClientManager, Registry.Day(), false);
		Reply(profile, Lines.Get("phone.invite_ok"), hangUp: true);
	}

	private static void HandleOrder(Profile profile, string code)
	{
		if (profile == null)
		{
			return;
		}
		if (Courier.IsOrderCoolingDown(profile, out int remainingDays))
		{
			ClearOrderSession(profile);
			PhoneServices.Clear(profile);
			Reply(profile, Lines.GetFormat("phone.order.cooldown", remainingDays), hangUp: true);
			return;
		}
		List<SideJobTemplates.Template> available = SideJobTemplates.OrdersFor(profile);
		if (available.Count == 0)
		{
			ClearOrderSession(profile);
			Invalid(profile);
			return;
		}
		string digits = new string(code.Where(char.IsDigit).ToArray());
		OrderSession session;
		if (!OrderSessions.TryGetValue(profile.id, out session))
		{
			session = new OrderSession { Available = available };
			OrderSessions[profile.id] = session;
			if (available.Count == 1)
			{
				session.Template = available[0];
			}
			else
			{
				session.AwaitingSource = true;
			}
		}
		if (string.IsNullOrEmpty(digits))
		{
			if (session.AwaitingSource)
			{
				Reply(profile, BuildSourcePrompt(session.Available), hangUp: false);
			}
			else if (session.PendingItem > 0)
			{
				Reply(profile, Lines.Hint("phone.order.quantity", "phone.order.quantity.hint"), hangUp: false);
			}
			else if (session.AwaitingConfirm)
			{
				Reply(profile, Lines.Get("phone.order.continue"), hangUp: false);
			}
			else
			{
				Reply(profile, Lines.Hint("phone.order.item", "phone.order.item.hint"), hangUp: false);
			}
			return;
		}
		if (session.AwaitingSource)
		{
			int sourceIndex;
			if (!int.TryParse(digits, out sourceIndex) || sourceIndex < 1 || sourceIndex > session.Available.Count)
			{
				Invalid(profile);
				return;
			}
			session.Template = session.Available[sourceIndex - 1];
			session.AwaitingSource = false;
			Reply(profile, Lines.Hint("phone.order.item", "phone.order.item.hint"), hangUp: false);
			return;
		}
		SideJobTemplates.Template template = session.Template;
		if (template == null)
		{
			ClearOrderSession(profile);
			Invalid(profile);
			return;
		}
		if (session.AwaitingConfirm)
		{
			if (digits == "1")
			{
				session.AwaitingConfirm = false;
				Reply(profile, Lines.Hint("phone.order.item", "phone.order.item.hint"), hangUp: false);
				return;
			}
			if (digits == "2")
			{
				if (session.Lines.Count == 0)
				{
					session.AwaitingConfirm = false;
					Reply(profile, Lines.Hint("phone.order.item", "phone.order.item.hint"), hangUp: false);
					return;
				}
				FinalizeOrder(profile, session);
				return;
			}
			Invalid(profile);
			return;
		}
		if (session.PendingItem > 0)
		{
			int qty;
			if (!int.TryParse(digits, out qty) || qty <= 0)
			{
				Invalid(profile);
				return;
			}
			if (session.TotalQuantity() + qty > template.OrderMax)
			{
				session.PendingItem = 0;
				session.AwaitingConfirm = true;
				Reply(profile, Lines.Get("phone.order.too_many") + "\n" + Lines.Get("phone.order.continue"), hangUp: false);
				return;
			}
			int pendingItemIndex = session.PendingItem;
			session.PendingItem = 0;
			SideJobTemplates.PoolItem pendingItem = template.Items[pendingItemIndex - 1];
			AddOrderQuantity(session, pendingItem.Id, qty);
			if (session.TotalQuantity() >= template.OrderMax || session.Lines.Count >= MaxOrderKinds)
			{
				FinalizeOrder(profile, session);
				return;
			}
			session.AwaitingConfirm = true;
			Reply(profile, Lines.Get("phone.order.continue"), hangUp: false);
			return;
		}
		int itemIndex;
		if (!int.TryParse(digits, out itemIndex) || itemIndex < 1 || itemIndex > template.Items.Count)
		{
			Invalid(profile);
			return;
		}
		session.PendingItem = itemIndex;
		Reply(profile, Lines.Hint("phone.order.quantity", "phone.order.quantity.hint"), hangUp: false);
	}

	private static void AddOrderQuantity(OrderSession session, string itemId, int quantity)
	{
		foreach (Courier.OrderEntry line in session.Lines)
		{
			if (line.ItemId == itemId)
			{
				line.Quantity += quantity;
				return;
			}
		}
		session.Lines.Add(new Courier.OrderEntry { ItemId = itemId, Quantity = quantity });
	}

	private static void FinalizeOrder(Profile profile, OrderSession session)
	{
		if (profile == null || session == null || session.Template == null || session.Lines.Count == 0)
		{
			return;
		}
		if (!Courier.PlaceOrder(profile, session.Template.SideJobId, session.Lines))
		{
			int remainingDays = 1;
			if (!Courier.IsOrderCoolingDown(profile, out remainingDays) || remainingDays <= 0)
			{
				remainingDays = 1;
			}
			ClearOrderSession(profile);
			PhoneServices.Clear(profile);
			Reply(profile, Lines.GetFormat("phone.order.cooldown", remainingDays), hangUp: true);
			return;
		}
		string summary = BuildOrderSummary(session);
		ClearOrderSession(profile);
		PhoneServices.Clear(profile);
		Reply(profile, summary + "\n" + Lines.Hint("phone.order.closing", "phone.order.closing.hint"), hangUp: true);
	}

	private static string BuildOrderSummary(OrderSession session)
	{
		List<string> lines = new List<string>();
		foreach (Courier.OrderEntry line in session.Lines)
		{
			SideJobTemplates.PoolItem item = session.Template.Items.Find(i => i.Id == line.ItemId);
			string label = item != null ? item.Label : line.ItemId;
			lines.Add(Lines.GetFormat("phone.order.line", label, line.Quantity));
		}
		return string.Join("\n", lines.ToArray());
	}

	private static string BuildSourcePrompt(List<SideJobTemplates.Template> templates)
	{
		string text = Lines.Get("phone.order.source");
		for (int i = 0; i < templates.Count; i++)
		{
			text += "\n" + (i + 1) + ". " + OrderTitle(templates[i]);
		}
		return text;
	}

	private static string OrderTitle(SideJobTemplates.Template template)
	{
		if (template == null)
		{
			return "";
		}
		if (!string.IsNullOrEmpty(template.Title))
		{
			return template.Title;
		}
		return Traits.NameOf(template.SideJobId);
	}

	private static void ClearOrderSession(Profile profile)
	{
		if (profile != null)
		{
			OrderSessions.Remove(profile.id);
		}
	}

	internal static void Reply(Profile profile, string text, bool hangUp)
	{
		try
		{
			Dialogue last;
			Dialogue dialogue = Dlg.Chain(profile.displayName, new string[1] { text }, out last);
			if (hangUp)
			{
				last.SetEndAction(delegate
				{
					EndCall(profile);
				});
			}
			DialoguePhoneUIManager.Instance.StartDialogue(dialogue);
		}
		catch (Exception ex)
		{
			Log.Warn("显示电话回复失败：" + ex.Message);
		}
	}

	private static void Invalid(Profile profile)
	{
		Reply(profile, Lines.Get("phone.invalid"), hangUp: false);
	}

	private static void EndCall(Profile profile)
	{
		try
		{
			PhoneServices.Clear(profile);
			ClearOrderSession(profile);
			PhoneUIManager.Instance.OnPhoneDialogEnd();
		}
		catch
		{
		}
	}
}

