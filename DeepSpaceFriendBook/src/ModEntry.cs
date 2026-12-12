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
		CustomPrototypes.Register();
		Phone.Register();
		PhoneDtmfBridge.Register();
		try
		{
			ModHook.OnGameLoadedLate += OnGameLoadedLate;
			ModHook.OnNewGameStarted += OnNewGameStarted;
			ModHook.OnShutterOpenedLate += Lifecycle.OnShutterOpened;
		ModHook.OnGoingSleepEarly += FreeAid.OnNight;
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
		}
		catch (Exception ex)
		{
			Log.Warn("补注册物品失败：" + ex.Message);
		}
	}

	private static void OnGameLoadedLate()
	{
		try
		{
			RegularRules.ResetPath();
			RegularRules.EnsureReady();
			Settings.RegisterCustomerRules();
			Registry.LoadForCurrentDay();
			Jobs.NormalizeAllFactions();
			Replacement.ClearCache();
			Courier.RestoreQueued();
			CustomPrototypes.Register();
			Phone.EnsureAll();
			Names.RepairFontGaps();
			Names.EnsureTemplate();
			Registry.PrunePending();
			Traits.AssignMissing();
			Traits.RefreshAll();
			Notebook.RefreshState();
			EnsureItemRegistered();
			Notebook.RepairExistingItems();
			Notebook.ReconcileDelivered();
			Notebook.RefreshBook();
			Card.RefreshState();
			ActiveVisits.Clear();
			InviteSongs.Clear();
			Arrival.ResetDailyState();
			Log.Msg("读档完成，档案 " + Registry.Count + " 份。");
		}
		catch (Exception ex)
		{
			Log.Error("读档初始化失败", ex);
		}
	}

	private static void OnNewGameStarted(string scenarioId)
	{
		try
		{
			RegularRules.ResetPath();
			Registry.ClearAll();
			Replacement.ClearCache();
			Notebook.RefreshState();
			EnsureItemRegistered();
			Card.RefreshState();
			ActiveVisits.Clear();
			InviteSongs.Clear();
			Arrival.ClearRenderLock();
			Arrival.ResetDailyState();
			Log.Msg("新游戏开始（剧本 " + scenarioId + "），档案已清空。");
		}
		catch (Exception ex)
		{
			Log.Error("新游戏初始化失败", ex);
		}
	}
}
