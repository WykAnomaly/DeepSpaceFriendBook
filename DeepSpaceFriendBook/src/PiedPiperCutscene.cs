using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 吹笛人彩蛋：用真实 GameItem 临时物品栏播放。没有笛子，就用游戏里的铅管代替。
/// 演出物品只存在于临时 PixelWindow 中，不进入玩家背包或存档。
/// </summary>
internal static class PiedPiperCutscene
{
	internal static void Play(Profile trustee)
	{
		try
		{
			(PixelWindow window, GameInventory inventory) = DirectoryUtils.CreateInventoryWindow(12, 4, false);
			if (window == null || inventory == null)
			{
				return;
			}
			window.Show();
			window.Center();
			List<GameItem> rats = new List<GameItem>();
			Add(inventory, "pipe_weapon");
			Add(inventory, "auto_butcher");
			for (int i = 0; i < 3; i++)
			{
				GameItem rat = Add(inventory, "rat");
				if (rat != null)
				{
					rats.Add(rat);
				}
			}
			GameItem meat = Add(inventory, "raw_meat");
			PiedPiperCutsceneRunner runner = new GameObject("dsfb_pied_piper_runner").AddComponent<PiedPiperCutsceneRunner>();
			runner.Setup(window, inventory, rats, meat, trustee);
		}
		catch (Exception ex)
		{
			Log.Warn("吹笛人演出启动失败：" + ex.Message);
		}
	}

	private static GameItem Add(GameInventory inventory, string id)
	{
		try
		{
			GameItem item = DirectoryMaster.Item(id, isOwned: false);
			if (item == null)
			{
				Log.Warn("吹笛人演出物品不存在：" + id);
				return null;
			}
			inventory.UncheckedAccept(item);
			return item;
		}
		catch (Exception ex)
		{
			Log.Warn("吹笛人演出放入物品失败：" + id + " / " + ex.Message);
			return null;
		}
	}
}

internal sealed class PiedPiperCutsceneRunner : MonoBehaviour
{
	private PixelWindow _window;
	private GameInventory _inventory;
	private List<GameItem> _rats;
	private GameItem _meat;
	private Profile _trustee;
	private float _time;
	private bool _spawnedMeat;

	internal void Setup(PixelWindow window, GameInventory inventory, List<GameItem> rats, GameItem meat, Profile trustee)
	{
		_window = window;
		_inventory = inventory;
		_rats = rats;
		_meat = meat;
		_trustee = trustee;
		_time = 0f;
	}

	private void Update()
	{
		_time += Time.deltaTime;
		if (!_spawnedMeat && _time >= 2.2f)
		{
			_spawnedMeat = true;
			try
			{
				if (_rats != null && _inventory != null)
				{
					foreach (GameItem rat in _rats)
					{
						if (rat != null)
						{
							_inventory.Expel(rat);
							rat.Destroy();
						}
					}
					_rats.Clear();
					_inventory.UncheckedAccept(DirectoryMaster.Item("raw_meat", isOwned: false));
				}
			}
			catch (Exception ex)
			{
				Log.Warn("吹笛人演出结算失败：" + ex.Message);
			}
		}
		if (_time >= 5.0f)
		{
			try
			{
				_window?.Hide();
				_window?.Destroy();
			}
			catch
			{
			}
			Destroy(base.gameObject);
		}
	}
}
