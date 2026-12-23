using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

internal enum VisitKind
{
	Home,
	Shop
}

/// <summary>
/// 串门：外出地点、初始拜访名单与每日次数。
/// </summary>
internal static class VisitSystem
{
	internal const int DailyLimit = 3;

	private const string StateKey = "visit_v1";
	private const string EntrySpriteKey = "dsfb_visit_entry";

	private static int _loadedDay = -1;
	private static int _used;
	private static Profile _target;
	private static VisitKind _kind;

	internal static Profile Target => _target;

	internal static VisitKind CurrentKind => _kind;

	// 这些职业在 roadmap 中有自己的店铺。退休职业使用 replacementPrototypes 作为货物来源。
	internal static readonly HashSet<string> ShopJobs = new HashSet<string>(StringComparer.Ordinal)
	{
		"artisan_chemist", "artisan_inventor", "artisan_farmer", "artisan_food_stall",
		"artisan_gunsmith", "retired_aquafarmer", "retired_farmer", "retired_chemist",
		"retired_water_merchant", "retired_junker", "retired_winemaker", "retired_rancher",
		"retired_gunsmith", "mystery_merchant"
	};

	internal static void Install()
	{
		AfterhourLocation.Register(new VisitLocation());
	}

	internal static void LoadState()
	{
		VisitShop.ResetStockCache();
		int today = Registry.Day();
		_loadedDay = today;
		_used = 0;
		try
		{
			string data = ModHelper.GetModData(Const.ModId, StateKey);
			if (!string.IsNullOrEmpty(data))
			{
				int day = Json.Int(data, "day", -1);
				if (day == today)
				{
					_used = Mathf.Clamp(Json.Int(data, "used", 0), 0, DailyLimit);
					_loadedDay = day;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取串门状态失败：" + ex.Message);
		}
	}

	internal static void ResetSession()
	{
		_target = null;
		_kind = VisitKind.Home;
	}

	private static void EnsureDay()
	{
		int today = Registry.Day();
		if (_loadedDay != today)
		{
			_loadedDay = today;
			_used = 0;
		}
	}

	internal static int UsedToday
	{
		get
		{
			EnsureDay();
			return _used;
		}
	}

	internal static int Remaining
	{
		get
		{
			EnsureDay();
			return Mathf.Max(0, DailyLimit - _used);
		}
	}

	private static void SaveState()
	{
		try
		{
			ModHelper.SetModData(Const.ModId, StateKey, "{\"day\":" + _loadedDay + ",\"used\":" + _used + "}");
		}
		catch (Exception ex)
		{
			Log.Warn("保存串门状态失败：" + ex.Message);
		}
	}

	internal static bool CanVisitHome(Profile p)
	{
		return p != null && !p.pendingRemoval && p.trades >= 1 && p.favor >= 50;
	}

	internal static bool CanVisitShop(Profile p)
	{
		return p != null && !p.pendingRemoval && p.trades >= 1 && !string.IsNullOrEmpty(p.jobId) && ShopJobs.Contains(p.jobId);
	}

	internal static bool HasDestination(Profile p)
	{
		return CanVisitHome(p) || CanVisitShop(p);
	}

	internal static string HomeKey(Profile p)
	{
		if (p == null)
		{
			return "dsfb_home_lower";
		}
		switch (p.faction)
		{
		case "FACTION_UPPER_LEVEL":
			return "dsfb_home_upper";
		case "FACTION_REVOLUTION":
			return "dsfb_home_revolution";
		case "FACTION_BLACK_MARKET":
			return "dsfb_home_black";
		case "FACTION_SECURITY":
			return "dsfb_home_security";
		default:
			return "dsfb_home_lower";
		}
	}

	internal static bool IsHostOutToday(Profile p)
	{
		return p != null && p.nightInviteActive && p.nightInviteDay == Registry.Day();
	}

	internal static Profile HomeGuest(Profile host)
	{
		try
		{
			if (host == null)
			{
				return null;
			}
			List<Profile> arrived = NightOuting.ArrivedAt("visit");
			if (arrived == null || arrived.Count == 0)
			{
				return null;
			}
			Profile principal = CommissionSystem.ActivePrincipal;
			if (CommissionSystem.HasActive && principal != null && principal.id != host.id)
			{
				foreach (Profile p in arrived)
				{
					if (p != null && p.id == principal.id)
					{
						return principal;
					}
				}
			}
			Profile only = null;
			int others = 0;
			foreach (Profile p in arrived)
			{
				if (p != null && p.id != host.id)
				{
					others++;
					only = p;
				}
			}
			return others == 1 ? only : null;
		}
		catch (Exception ex)
		{
			Log.Warn("判断拜访住宅同行者失败：" + ex.Message);
			return null;
		}
	}

	internal static List<Profile> EligibleProfiles()
	{
		List<Profile> result = new List<Profile>();
		try
		{
			foreach (Profile profile in Registry.All)
			{
				if (HasDestination(profile))
				{
					result.Add(profile);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("读取串门名单失败：" + ex.Message);
		}
		return result;
	}

	internal static bool Begin(Profile p, VisitKind kind)
	{
		EnsureDay();
		if (p == null || !HasDestination(p))
		{
			return false;
		}
		if (kind == VisitKind.Home && !CanVisitHome(p))
		{
			return false;
		}
		if (kind == VisitKind.Shop && !CanVisitShop(p))
		{
			return false;
		}
		if (kind == VisitKind.Home && IsHostOutToday(p))
		{
			Notify(L10n.F("ui.visit.not_home", p.displayName));
			return false;
		}
		if (_used >= DailyLimit)
		{
			Notify(L10n.T("ui.visit.limit"));
			return false;
		}
		_used++;
		SaveState();
		_target = p;
		_kind = kind;
		VisitBook.Close();
		VisitViews.Open(p, kind);
		if (kind == VisitKind.Home && CommissionSystem.CanMeetAtHome(p))
		{
			CommissionSystem.StartHomeMeet(p);
		}
		return true;
	}

	internal static void ReturnToBook()
	{
		VisitViews.Close();
		_target = null;
		SetStage(EntrySpriteKey);
		VisitBook.Open();
	}

	internal static void LeaveScene()
	{
		// 先触发原版离开流程；如果因为地上有物品弹出可取消的提示，档案簿/熟客界面
		// 必须留在屏幕上，取消后才能再次点击离开。真正确认返回时 VisitLocation.Leave()
		// 才负责关闭这些窗口并重置会话。
		try
		{
			if (MapUIManager.Instance != null && MapUIManager.Instance.Current != null && MapUIManager.Instance.Current.Id == "visit")
			{
				MapUIManager.Instance.Return();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("离开串门场景失败：" + ex.Message);
		}
	}

	internal static void SetStage(string homeKey)
	{
		try
		{
			VisitLocation.SetBackground(string.IsNullOrEmpty(homeKey) ? EntrySpriteKey : homeKey);
		}
		catch (Exception ex)
		{
			Log.Warn("切换串门背景失败：" + ex.Message);
		}
	}

	internal static string EntrySpriteKeyForViews()
	{
		return EntrySpriteKey;
	}

	internal static string[] TableItems(Profile p)
	{
		switch (p?.faction)
		{
		case "FACTION_UPPER_LEVEL":
			return new[] { "香槟", "精致点心", "水果拼盘", "红茶" };
		case "FACTION_REVOLUTION":
			return new[] { "黑咖啡", "压缩口粮", "罐头水果", "清水" };
		case "FACTION_BLACK_MARKET":
			return new[] { "烈酒", "腌肉", "热带水果", "走私汽水" };
		case "FACTION_SECURITY":
			return new[] { "热茶", "三明治", "苹果", "能量饮料" };
		default:
			return new[] { "合成茶", "面包", "苹果", "合成果汁" };
		}
	}

	internal static string[] TableItemIds(Profile p)
	{
		switch (p?.faction)
		{
		case "FACTION_UPPER_LEVEL":
			return new[] { "vbe_champagne_bottle", "li_eat_snackbar", "nutrifruit", "processed_juice" };
		case "FACTION_REVOLUTION":
			return new[] { "coffee_bean", "li_eat_snackbar", "nutrifruit", "bottled_water" };
		case "FACTION_BLACK_MARKET":
			return new[] { "red_beer", "processed_meat", "nutrifruit", "soda_red" };
		case "FACTION_SECURITY":
			return new[] { "more_fox_teapot", "ribwich", "nutrifruit", "energy_drink" };
		default:
			return new[] { "processed_juice", "ribwich", "nutrifruit", "soda_red" };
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
}

/// <summary>
/// “串门”外出地点。到达后显示拜访名单，不混入普通夜间地点。
/// </summary>
internal sealed class VisitLocation : AfterhourLocation
{
	private static VisitLocation _instance;
	private GameObject _stage;
	private GameObject _panel;
	private GameObject _homeForeground;
	private GameObject _homeHost;
	private GameObject _homeGuest;

	internal VisitLocation()
	{
		_instance = this;
	}

	public override string Id => "visit";

	public override string Source => Const.ModId;

	public override string ImageKey => "deep_space_friend_book:dsfb_visit_entry";

	public override string BackgroundKey => "deep_space_friend_book:" + "dsfb_visit_entry";

	public override string AmbienceId => "";

	public override bool UsesAfterhourBag => true;

	public override bool ShowsStoreCounters => false;

	public override bool CountsDumpedWaste => false;

	public override GameObject StageObject
	{
		get
		{
			try
			{
				if (_stage == null)
				{
					_stage = new GameObject("dsfb_visit_stage");
					SpriteRenderer renderer = _stage.AddComponent<SpriteRenderer>();
					renderer.sortingOrder = 20;
					renderer.sprite = GetSprite("dsfb_visit_entry");
					_stage.AddComponent<VisitStageMarker>();
				}
				return _stage;
			}
			catch (Exception ex)
			{
				Log.Warn("创建串门舞台失败：" + ex.Message);
				return null;
			}
		}
	}

	public override GameObject PanelObject
	{
		get
		{
			if (_panel == null)
			{
				_panel = new GameObject("dsfb_visit_empty_panel");
				_panel.SetActive(false);
			}
			return _panel;
		}
	}

	public override string GetTitle()
	{
		return L10n.T("ui.visit.title");
	}

	// 店铺内：frontInvWindow 作为左侧橱窗/待售货物，backInvWindow 作为柜台购买区。
	// 两者底边统一对齐到柜台台面下沿，避免一个悬浮在上方、一个掉到下方。
	private const float ShopCounterBottomRatio = 0.61f;

	public override Vector2? GetFrontCounterPosition(int canvasWidth, int canvasHeight)
	{
		float bottom = -(float)canvasHeight * ShopCounterBottomRatio;
		int height = EmporiumEntry.Instance != null && EmporiumEntry.Instance.frontInvWindow != null ? EmporiumEntry.Instance.frontInvWindow.heightPixels : 0;
		return new Vector2((float)canvasWidth * 0.005f, bottom + height);
	}

	public override Vector2? GetBackCounterPosition(int canvasWidth, int canvasHeight)
	{
		float bottom = -(float)canvasHeight * ShopCounterBottomRatio;
		int height = EmporiumEntry.Instance != null && EmporiumEntry.Instance.backInvWindow != null ? EmporiumEntry.Instance.backInvWindow.heightPixels : 0;
		return new Vector2((float)canvasWidth * 0.32f, bottom + height);
	}

	public override string GetPanelTitle()
	{
		return GetTitle();
	}

	public override bool IsDiscovered()
	{
		try
		{
			return Registry.Count > 0;
		}
		catch
		{
			return false;
		}
	}

	public override void Arrive()
	{
		try
		{
			VisitSystem.ResetSession();
			SetBackground("dsfb_visit_entry");
			VisitBook.Open();
		}
		catch (Exception ex)
		{
			Log.Error("进入串门场景失败", ex);
		}
	}

	public override void Leave()
	{
		try
		{
			VisitBook.Close();
			VisitViews.Close();
			VisitSystem.ResetSession();
		}
		catch (Exception ex)
		{
			Log.Warn("离开串门场景清理失败：" + ex.Message);
		}
	}

	internal static void SetStageVisible(bool visible)
	{
		try
		{
			if (_instance != null && _instance._stage != null)
			{
				_instance._stage.SetActive(visible);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("切换串门舞台显示失败：" + ex.Message);
		}
	}

	internal static void ShowHomeComposition(Profile host, Profile guest)
	{
		try
		{
			if (_instance == null || _instance._stage == null || host == null)
			{
				return;
			}
			ClearHomeLayers();
			SpriteRenderer background = _instance._stage.GetComponent<SpriteRenderer>();
			if (background == null)
			{
				return;
			}
			Sprite foregroundSprite = GetSprite(VisitSystem.HomeKey(host) + "_front");
			if (foregroundSprite != null)
			{
				GameObject foreground = new GameObject("dsfb_home_foreground");
				foreground.transform.SetParent(_instance._stage.transform, false);
				SpriteRenderer renderer = foreground.AddComponent<SpriteRenderer>();
				renderer.sprite = foregroundSprite;
				renderer.sortingOrder = background.sortingOrder + 2;
				_instance._homeForeground = foreground;
			}
			bool two = guest != null && guest.id != host.id;
			_instance._homeHost = CreateHomePortrait(background, host, two ? -0.17f : 0f, VisitSystem.HomeKey(host));
			if (two)
			{
				_instance._homeGuest = CreateHomePortrait(background, guest, 0.17f, VisitSystem.HomeKey(host));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("创建住宅人物层失败：" + ex.Message);
		}
	}

	internal static GameObject CreateHomePortrait(SpriteRenderer background, Profile p, float horizontalOffset, string homeKey)
	{
		try
		{
			if (background == null || p == null || SpriteDict.Instance == null)
			{
				return null;
			}
			string spriteName = p.spriteName;
			if (string.IsNullOrEmpty(spriteName))
			{
				spriteName = Sprites.Concrete("default", p.faction, p.Female);
			}
			Sprite sprite = PortraitStudioCompat.Resolve(spriteName);
			if (sprite == null)
			{
				return null;
			}
			Bounds bounds = background.bounds;
			float targetHeight = bounds.size.y * 0.52f * 1.5f;
			float scale = sprite.bounds.size.y > 0f ? targetHeight / sprite.bounds.size.y : 1f;
			Transform parent = background.transform;
			Vector3 parentScale = parent.lossyScale;
			GameObject go = new GameObject("dsfb_home_portrait_" + p.id);
			go.transform.SetParent(parent, false);
			SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
			renderer.sprite = sprite;
			renderer.sortingOrder = background.sortingOrder + 1;
			go.transform.localScale = new Vector3(scale / Mathf.Max(0.0001f, parentScale.x), scale / Mathf.Max(0.0001f, parentScale.y), 1f);
			// 原版立绘底部对齐、顶部透明。优先让立绘底边对齐桌面顶部；
			// 若不透明区顶部会越过屏幕顶端的 5% 安全带，则把不透明区顶部压到该边界。
			float tableTopRatio = HomeTableDisplay.TableTopRatio(homeKey);
			float preferredBottom = bounds.min.y + bounds.size.y * (1f - tableTopRatio);
			float topFraction = PortraitAlpha.TopFraction(sprite, out bool alphaFallback);
			float opaqueHeight = targetHeight * (1f - topFraction);
			float topLimit = bounds.max.y - bounds.size.y * 0.05f;
			bool clamped = preferredBottom + opaqueHeight > topLimit;
			float bottom = clamped ? topLimit - opaqueHeight : preferredBottom;
			float desiredCenterX = bounds.center.x + bounds.size.x * horizontalOffset;
			// 不能假设 sprite 的 pivot 在整张贴图中心：ComfyStrangers 的下半身扩展立绘
			// 把 pivot 固定在上半身中心，直接用 bounds 中心定位会整体偏移。
			Vector3 spriteLocal = sprite.bounds.center;
			go.transform.position = new Vector3(desiredCenterX - spriteLocal.x * scale, bottom - sprite.bounds.min.y * scale, background.transform.position.z - 0.01f);
			Bounds rendered = renderer.bounds;
			Log.Msg(string.Format("[HomePortrait] home={0} profile={1} sprite={2} topTransparent={3:F4} alphaFallback={4} targetHeight={5:F1} bgBottom={6:F1} bgHeight={7:F1} tableTopRatio={8:F4} tableTop={9:F1} preferredBottom={10:F1} opaqueHeight={11:F1} topLimit={12:F1} clamped={13} finalBottom={14:F1} finalFullTop={15:F1} finalOpaqueTop={16:F1} pivot={17} spriteBounds=({18:F2},{19:F2},{20:F2},{21:F2}) rendered=({22:F2},{23:F2},{24:F2},{25:F2})", homeKey, p.displayName, sprite.name, topFraction, alphaFallback, targetHeight, bounds.min.y, bounds.size.y, tableTopRatio, bounds.min.y + bounds.size.y * (1f - tableTopRatio), preferredBottom, opaqueHeight, topLimit, clamped, bottom, bottom + targetHeight, bottom + opaqueHeight, sprite.pivot, sprite.bounds.center.x, sprite.bounds.center.y, sprite.bounds.size.x, sprite.bounds.size.y, rendered.center.x, rendered.center.y, rendered.size.x, rendered.size.y));
			return go;
		}
		catch (Exception ex)
		{
			Log.Warn("创建住宅人物立绘失败：" + ex.Message);
			return null;
		}
	}

	internal static void ClearHomeLayers()
	{
		if (_instance == null)
		{
			return;
		}
		if (_instance._homeForeground != null)
		{
			UnityEngine.Object.Destroy(_instance._homeForeground);
		}
		if (_instance._homeHost != null)
		{
			UnityEngine.Object.Destroy(_instance._homeHost);
		}
		if (_instance._homeGuest != null)
		{
			UnityEngine.Object.Destroy(_instance._homeGuest);
		}
		_instance._homeForeground = null;
		_instance._homeHost = null;
		_instance._homeGuest = null;
	}

	internal static void SetBackground(string key)
	{
		try
		{
			if (_instance == null || _instance._stage == null)
			{
				return;
			}
			ClearHomeLayers();
			SpriteRenderer renderer = _instance._stage.GetComponent<SpriteRenderer>();
			if (renderer != null)
			{
				Sprite sprite = GetSprite(key);
				if (sprite != null)
				{
					renderer.sprite = sprite;
					renderer.sortingOrder = 20;
					renderer.gameObject.SetActive(true);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("设置串门背景失败：" + ex.Message);
		}
	}

	internal static Sprite GetSprite(string key)
	{
		try
		{
			if (CustomUIManager.Instance == null)
			{
				return null;
			}
			Sprite sprite = CustomUIManager.Instance.GetSprite(Const.ModId + ":" + key, quiet: true);
			if (sprite == null && key != "dsfb_visit_entry")
			{
				sprite = CustomUIManager.Instance.GetSprite(Const.ModId + ":dsfb_visit_entry", quiet: true);
			}
			return sprite;
		}
		catch
		{
			return null;
		}
	}
}

internal sealed class VisitStageMarker : MonoBehaviour
{
}
