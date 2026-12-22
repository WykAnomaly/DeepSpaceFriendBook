using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>陌生客收到免费物品后的三档反应，以及“记住商品”的次日回访。</summary>
internal static class StrangerGifts
{
	private sealed class Memory
	{
		internal string Key;
		internal StoreClient Source;
		internal string Name;
		internal string Sprite;
		internal string Faction;
		internal string Prototype;
		internal string ItemId;
		internal int DueDay;
		internal bool Fulfilled;
		internal bool Active;
		internal int ReturnDay;
	}

	private static readonly List<Memory> Memories = new List<Memory>();

	private static readonly HashSet<StoreClient> HandledFreeSales = new HashSet<StoreClient>();

	private static readonly HashSet<string> Special = new HashSet<string>(StringComparer.Ordinal)
	{
		"scavBlood", "upperLevelCitizenPowerBuying", "waterScavenger", "scavWaterMinor"
	};

	internal static void OnFreeSale(GameItem item, StoreClient client, int value)
	{
		try
		{
			if (item == null || client == null)
			{
				return;
			}
			string key = client.identifier ?? "";
			if (key.StartsWith("rr_mem_", StringComparison.Ordinal))
			{
				Memory memory = Memories.Find(m => m.Key == key);
				if (memory != null)
				{
					memory.Fulfilled = true;
					memory.ReturnDay = Registry.Day() + 1;
				}
				return;
			}
			string admissionReason;
			if (!RegularAdmission.CanConvert(client, out admissionReason))
			{
				return;
			}
			if (!HandledFreeSales.Add(client))
			{
				return;
			}
			ShowFreeLine(client);
			bool special = Special.Contains(key);
			int roll = RNG.GetRandomInt(0, 99);
			int convertThreshold = (special ? 70 : 40);
			int noEffectThreshold = (special ? 99 : 80);
			string outcome;
			if (roll < convertThreshold)
			{
				Profile profile = Arrival.NewPotential(client);
				if (profile != null)
				{
					profile.gracePoints += Gifts.GraceFromSavedCredits(value);
					Favor.OnFreeConversion(profile, "陌生客免费转化 ");
					Registry.SaveMain();
					Log.Msg("陌生客转化：" + profile.displayName + "（免费赠与 " + value + "）");
					outcome = L10n.T("stranger.outcome.convert");
				}
				else
				{
					outcome = L10n.T("stranger.outcome.convert_fail");
				}
			}
			else if (roll < noEffectThreshold)
			{
				outcome = L10n.T("stranger.outcome.none");
			}
			else
			{
				Memories.Add(new Memory
				{
					Key = "rr_mem_" + Guid.NewGuid().ToString("N"),
					Source = client,
					Name = client.displayName,
					Sprite = client.spriteName,
					Faction = client.clientFaction,
					Prototype = client.identifier,
					ItemId = item.identifier,
					DueDay = Registry.Day() + 1
				});
				Log.Msg("陌生客记住商品：" + client.displayName + " / " + item.identifier);
				outcome = L10n.T("stranger.outcome.remember");
			}
			ShowTestRoll(roll, outcome, convertThreshold);
		}
		catch (Exception ex)
		{
			Log.Warn("陌生客赠与处理失败：" + ex.Message);
		}
	}

	private static void ShowFreeLine(StoreClient client)
	{
		try
		{
			Dialogue dialogue = new Dialogue().SetText(client.displayName, Lines.Get("stranger.free_offer"));
			DialogUIManager.Instance.DisplayClientText(dialogue);
		}
		catch (Exception ex)
		{
			if (Settings.Debug)
			{
				Log.Warn("陌生客免费对话显示失败：" + ex.Message);
			}
		}
	}

	private static void ShowTestRoll(int roll, string outcome, int threshold)
	{
		try
		{
			if (Settings.TestMode)
			{
				Notify(L10n.F("stranger.test.free", roll, outcome, threshold));
			}
		}
		catch
		{
		}
	}

	internal static void CancelPendingFor(StoreClient client)
	{
		if (client == null)
		{
			return;
		}
		try
		{
			int removed = Memories.RemoveAll(m => m != null && (m.Source == client || (m.Source == null && m.Prototype == client.identifier && m.Name == client.displayName)));
			if (removed > 0)
			{
				Log.Msg("名片转化取消陌生客记忆回访：" + client.displayName);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("取消记忆回访失败：" + ex.Message);
		}
	}

	internal static void TryQueueMemories(StoreClientManager manager, int day)
	{
		try
		{
			foreach (Memory memory in new List<Memory>(Memories))
			{
				if (memory.Active || memory.DueDay != day)
				{
					continue;
				}
				StoreClient client = Build(memory);
				if (client == null)
				{
					continue;
				}
				manager.clientStack.Add(client);
				memory.Active = true;
				Log.Msg("记忆客回访：" + memory.Name);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("记忆客排队失败：" + ex.Message);
		}
	}

	internal static void QueueTestMemory()
	{
		try
		{
			Memory memory = Memories.Find(m => m != null && !m.Active);
			if (memory == null)
			{
				// Notify(Lines.Get("test.none"));
				return;
			}
			StoreClient client = Build(memory);
			if (client == null)
			{
				// Notify(Lines.Get("test.none"));
				return;
			}
			PlayerStore.Instance.storeClientManager.clientStack.Insert(0, client);
			memory.Active = true;
			Log.Msg("测试记忆客：已插入队首 " + memory.Name);
		}
		catch (Exception ex)
		{
			Log.Warn("测试记忆客失败：" + ex.Message);
		}
	}

	private static StoreClient Build(Memory memory)
	{
		try
		{
			StoreClient client = new StoreClient();
			client.identifier = memory.Key;
			client.displayName = memory.Name;
			client.realName = memory.Name;
			client.spriteName = memory.Sprite;
			client.clientFaction = memory.Faction;
			client.clientIntent = StoreClient.ClientIntent.BUY;
			client.SetBudget(500);
			client.clientBuyingIdList.Add(memory.ItemId);
			client.onItemAddedToWeighted = delegate(GameItem item)
			{
				if (item != null)
				{
					item.RemoveFeatureByCategory("bribeDonation");
					item.AddItemFeature(ItemFeatureList.Donation());
				}
			};
			string[] memoryTexts = new string[2] { Lines.Get("memory.greeting"), Lines.Get("memory.second") };
			Dialogue memoryLast;
			client.mainDialogue = Dlg.Chain(memory.Name, memoryTexts, out memoryLast);
			Dialogue memoryDoneLast;
			client.allDoneDialogue = Dlg.Chain(memory.Name, new string[1] { Lines.Get("memory.leave") }, out memoryDoneLast);
			memoryDoneLast.SetEndAction(delegate
			{
				DialogUIManager.Instance.CurrentClientLeave();
			});
			client.OnDismiss = delegate
			{
				Finish(memory);
			};
			client.AddBasicDialog();
			client.CompleteClientCreation();
			return client;
		}
		catch (Exception ex)
		{
			Log.Warn("构建记忆客失败：" + ex.Message);
			return null;
		}
	}

	private static void Notify(string text)
	{
		try
		{
			StoreUIManager.Instance.Notify(text);
		}
		catch
		{
		}
	}

	private static void Finish(Memory memory)
	{
		try
		{
			memory.Active = false;
			if (memory.Fulfilled)
			{
				if (RNG.Roll(70))
				{
					memory.Fulfilled = false;
					memory.DueDay = Registry.Day() + 1;
				}
				else
				{
					Memories.Remove(memory);
				}
			}
			else
			{
				if (RNG.Roll(25))
				{
					PlayerStore.Instance.isVandalized = true;
					PlayerStore.Instance.daySinceLastVandalism = 0;
					NightLog.VandalizedByFaction(memory.Faction);
					Log.Msg("记忆客没拿到东西，店铺被破坏：" + memory.Name);
				}
				Memories.Remove(memory);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("记忆客结算失败：" + ex.Message);
		}
	}
}
