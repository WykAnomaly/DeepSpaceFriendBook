using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

public class ModEntry : IMod
{
	private static bool _activated;

	public void Init(ModManifest manifest)
	{
		Log.Attach(new ModLog(manifest));
		try
		{
			ModHook.OnModItemDirectoryInit += OnItemDirectoryInit;
		}
		catch (Exception ex)
		{
			Log.Warn("订阅物品目录事件失败：" + ex.Message);
		}
		Log.Msg("已加载（v" + ((manifest != null) ? manifest.ModVersion : "?") + "），等待本地化就绪后初始化。");
		Bootstrap.Run(Activate);
	}

	public void OnEnable()
	{
	}

	public void OnDisable()
	{
	}

	private static void Activate()
	{
		if (_activated)
		{
			return;
		}
		_activated = true;
		Hook.Arm();
		Settings.Register();
		SettingsHotkey.Create();
		DeferredCommit.Install();
		OutingUiVisibility.Install();
		DialogueBubbleAnchors.Install();
		CommissionDialoguePanel.Install();
		FontFallback.Ensure();
		CustomPrototypes.Register();
		VanillaPrototypeFactories.Register();
		FoodBankSupplierPrototype.Register();
		Phone.Register();
		PhoneDtmfBridge.Register();
		VisitSystem.Install();
		CommissionSystem.Install();
		CommissionRoomUnlock.Register();
		try
		{
			ModHook.OnCreateTooltipLate += CommissionSlip.RefreshTooltip;
			ModHook.OnGameLoadedLate += OnGameLoadedLate;
			ModHook.OnNewGameStarted += OnNewGameStarted;
			ModHook.OnShutterOpenedLate += Lifecycle.OnShutterOpened;
			ModHook.OnGoingSleepEarly += FreeAid.OnNight;
			ModHook.OnGoingSleepEarly += NightOuting.ResolveDayEnd;
			ModHook.OnAfterhourArriveEarly += OutingPerfume.BeginOuting;
			ModHook.OnAfterhourArriveLate += NightOuting.ResolveArrival;
			ModHook.OnAfterhourLeaveLate += NightOuting.ResolveLeave;
			// OnReturningStoreEarly 在去程的 CloseUI 中也会触发，会提前清掉本次外出香水；
			// 改为真正离开夜间地点后再结束。
			ModHook.OnAfterhourLeaveLate += OutingPerfume.EndOuting;
			ModHook.OnWakingUpEarly += OutingPerfume.OnWakingUp;
			NightSummary.Install();
			ModHook.OnGenerateCustomerNormal += Arrival.TryQueueRegular;
		}
		catch (Exception ex)
		{
			Log.Warn("订阅游戏事件失败：" + ex.Message);
		}
		EnsureItemRegistered();
		Log.Msg("初始化完成。");
	}

	private static void OnItemDirectoryInit(ModItemDirectory directory)
	{
		if (!(directory == null))
		{
			Notebook.RegisterBook(directory);
			Card.Register(directory);
			FreeLabeler.Register(directory);
			CommissionSlip.Register(directory);
		}
	}

	private static void EnsureItemRegistered()
	{
		try
		{
			if (!Notebook.ItemReady)
			{
				ModItemDirectory modItemDirectory = Notebook.LocateDirectory();
				if (modItemDirectory == null)
				{
					Log.Warn("找不到模组物品目录，等待目录初始化事件。");
				}
				else
				{
					Notebook.RegisterBook(modItemDirectory);
				}
			}
			if (!FreeLabeler.ItemReady)
			{
				ModItemDirectory modItemDirectory2 = Notebook.LocateDirectory();
				if (modItemDirectory2 != null)
				{
					FreeLabeler.Register(modItemDirectory2);
				}
			}
			if (!CommissionSlip.ItemReady)
			{
				ModItemDirectory modItemDirectory3 = Notebook.LocateDirectory();
				if (modItemDirectory3 != null)
				{
					CommissionSlip.Register(modItemDirectory3);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("补注册物品失败：" + ex.Message);
		}
	}

	private static void OnGameLoadedLate()
	{
		Registry.BeginBatch();
		try
		{
			Localization.ReloadAtLoad();
			FontFallback.Ensure();
			DeferredCommit.Reset();
			RegularRules.ResetPath();
			RegularRules.EnsureReady();
			Settings.RegisterCustomerRules();
			Registry.LoadForCurrentDay();
			SalonSystem.LoadState();
			OutingPerfume.LoadState();
			Jobs.NormalizeAllFactions();
			Replacement.ClearCache();
			Replacement.LoadState();
			Courier.RestoreQueued();
			CustomPrototypes.Register();
			VanillaPrototypeFactories.Register();
			FoodBankSupplierPrototype.Register();
			Phone.EnsureAll();
			Names.RepairFontGaps();
			Names.EnsureTemplate();
			Registry.PrunePending();
			Traits.AssignMissing();
			Traits.RefreshAll();
			Sprites.RepairAll();
			Notebook.RefreshState();
			EnsureItemRegistered();
			Notebook.RepairExistingItems();
			Notebook.ReconcileDelivered();
			Notebook.RefreshBook();
			Card.RefreshState();
			ActiveVisits.Clear();
			InviteSongs.Clear();
			NightOuting.Reset();
			Arrival.ResetDailyState();
			VisitSystem.LoadState();
			CommissionSystem.OnGameLoaded();
			Log.Msg("读档完成，档案 " + Registry.Count + " 份。");
		}
		catch (Exception ex)
		{
			Log.Error("读档初始化失败", ex);
		}
		finally
		{
			Registry.EndBatch();
		}
	}

	private static void OnNewGameStarted(string scenarioId)
	{
		try
		{
			DeferredCommit.Reset();
			RegularRules.ResetPath();
			FontFallback.Ensure();
			Registry.ClearAll();
			SalonSystem.ResetAll();
			OutingPerfume.ResetAll();
			Replacement.ClearCache();
			Replacement.ResetState();
			Notebook.RefreshState();
			EnsureItemRegistered();
			Card.RefreshState();
			TraitDaily.Reset();
			ActiveVisits.Clear();
			InviteSongs.Clear();
			NightOuting.Reset();
			Arrival.ClearRenderLock();
			Arrival.ResetDailyState();
			VisitSystem.ResetSession();
			VisitSystem.LoadState();
			CommissionSystem.ResetSession();
			Log.Msg("新游戏开始（剧本 " + scenarioId + "），档案已清空。");
		}
		catch (Exception ex)
		{
			Log.Error("新游戏初始化失败", ex);
		}
	}
}
