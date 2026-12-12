using System;

namespace DeepSpaceFriendBook;

/// <summary>
/// 模组专用打标机：不修改原版 Labeler，只在双击时切换自身模式，
/// 再通过原版物品目标/拖放系统给目标物品打上免费或正常标签。
/// </summary>
internal static class FreeLabeler
{
	internal const string ItemId = "dsfb_free_labeler";

	private const string ModeTag = "DSFB_FREE_LABELER_FREE_BOOL";

	private const string OwnTag = "DSFB_FREE_LABELER_TAG";

	private static ModItemDirectory _dir;

	private static bool _ready;

	internal static bool ItemReady => _ready;

	internal static void Register(ModItemDirectory directory)
	{
		if (directory != null)
		{
			_dir = directory;
		}
		EnsureItem();
	}

	private static void EnsureItem()
	{
		if (_dir == null)
		{
			_dir = Notebook.LocateDirectory();
		}
		if (_dir == null)
		{
			return;
		}
		try
		{
			if (_dir.factoryDictionary != null && (!_ready || !_dir.Has(ItemId)))
			{
				_dir.Remove(ItemId);
				_ready = _dir.Add(ItemId, CreateItem);
			}
		}
		catch (Exception ex)
		{
			Log.Error("注册免费打标机失败", ex);
		}
	}

	internal static bool EnsureAvailable()
	{
		try
		{
			if (PlayerHasItem())
			{
				return true;
			}
			Register(_dir);
			GameItem item = NewItem(owned: true);
			if (item == null)
			{
				Log.Warn("每日补发免费打标机失败：生成失败");
				return false;
			}
			if (!Drop.IntoStore(item))
			{
				Log.Warn("每日补发免费打标机失败：柜台/库存/地面都满，明天再试");
				try { item.Destroy(); } catch { }
				return false;
			}
			Log.Msg("每日补发免费打标机：dsfb_free_labeler");
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("每日补发免费打标机失败：" + ex.Message);
			return false;
		}
	}

	internal static bool PlayerHasItem()
	{
		try
		{
			return EmporiumEntry.Instance != null && EmporiumEntry.Instance.HaveItem(ItemId, ownedOnly: false);
		}
		catch
		{
			return false;
		}
	}

	private static GameItem NewItem(bool owned)
	{
		EnsureItem();
		GameItem item = null;
		try
		{
			item = DirectoryMaster.Item(ItemId, owned);
			if (item != null && !string.IsNullOrEmpty(item.name) && item.name != ItemId)
			{
				return item;
			}
		}
		catch
		{
		}
		item = CreateItem();
		GeneralHelper.SetItemOwned(item, owned);
		if (item.uniqueId == 0)
		{
			item.uniqueId = PlayerStore.Instance.GetUniqueID();
		}
		return item;
	}

	private static GameItem CreateItem()
	{
		GameItem item = ItemDirectory.CreateEmptyItem(ItemId);
		ApplyFields(item);
		return item;
	}

	private static void ApplyFields(GameItem item)
	{
		if (item == null)
		{
			return;
		}
		item.name = L10n.T("ui.d4ee33025216");
		item.shortDescription = Description(item);
		item.flavorText = L10n.T("ui.3d5b90aeb809");
		item.SetSpriteAndShape("Items/items_tool", "labeler");
		item.unitValue = 0L;
		item.EnableTag("IMPORTANT_TAG");
		item.EnableTag("NOT_FOR_RESALE");
		item.EnableTag("MAGNIFYING_GLASS");
		item.EnableTag(OwnTag);
		item.ModifyTag(ModeTag, delegate(TagState state)
		{
			state.Enable().SetBool(true);
		});
		item.DisableTag("LABELER_TAG");
		item.maySelectSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
		item.canSelectSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
		item.mayToggleSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
		item.canToggleSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
		item.onToggleSlotItemFunc = delegate(GameItem s, GameInventory _, SlotMarker _)
		{
			Toggle(s);
		};
		item.mayThisTargetItemFunc = (GameItem s, GameItem t) => CanTarget(s, t);
		item.canThisTargetItemFunc = (GameItem s, GameItem t) => CanTarget(s, t);
		item.onThisTargetItemFunc = delegate(GameItem s, GameItem t)
		{
			Apply(s, t);
		};
	}

	private static string Description(GameItem item)
	{
		string mode = IsFreeMode(item)
			? L10n.T("ui.d490600c703b")
			: L10n.T("ui.95f1781ed6ac");
		return L10n.F("ui.5b3910fc2efb", mode);
	}

	private static bool IsFreeMode(GameItem item)
	{
		try
		{
			return item != null && item.GetTagReadonly(ModeTag).GetBool();
		}
		catch
		{
			return false;
		}
	}

	private static void Toggle(GameItem item)
	{
		try
		{
			bool free = !IsFreeMode(item);
			item.ModifyTag(ModeTag, delegate(TagState state)
			{
				state.Enable().SetBool(free);
			});
			item.shortDescription = Description(item);
			item.Validate();
			EmporiumAudioPlayer.Instance?.audioLabeler?.Play();
			Log.Msg("免费打标机模式：" + (free ? "免费" : "正常"));
		}
		catch (Exception ex)
		{
			Log.Warn("切换免费打标机模式失败：" + ex.Message);
		}
	}

	private static bool CanTarget(GameItem source, GameItem target)
	{
		try
		{
			return source != null && target != null && source != target
				&& GeneralHelper.IsItemOwned(source, target)
				&& !target.IsTag(OwnTag);
		}
		catch
		{
			return false;
		}
	}

	private static void Apply(GameItem source, GameItem target)
	{
		try
		{
			if (!CanTarget(source, target))
			{
				return;
			}
			bool free = IsFreeMode(source);
			ItemFeature feature = target.FindItemFeatureByCategory("CATEGORY_FREE");
			string current = feature?.GetCurrentItemCondition()?.identifier;
			if (free)
			{
				if (current == "freeFree")
				{
					return;
				}
				if (feature == null)
				{
					target.AddItemFeature(ItemFeatureList.FreeFeature());
				}
				else
				{
					feature.SetConditions(ItemConditionList.CreateFreeFree(), ItemConditionList.CreateFreeFree());
				}
			}
			else
			{
				if (feature == null)
				{
					return;
				}
				target.RemoveFeatureByCategory("CATEGORY_FREE");
			}
			target.Validate();
			EmporiumAudioPlayer.Instance?.audioLabeler?.Play();
			Log.Msg("免费打标：" + target.GetDisplayName() + " → " + (free ? "免费" : "正常"));
		}
		catch (Exception ex)
		{
			Log.Warn("免费打标失败：" + ex.Message);
		}
	}
}
