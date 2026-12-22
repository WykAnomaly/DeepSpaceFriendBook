using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 成交等热点路径只更新内存并记脏，在帧末统一刷新特质、更新游戏存档内的 ModData 数据并按需重建档案簿，
/// 避免批量成交时每件物品都做一次整份档案序列化和整本档案簿重建。落盘由原版存档流程负责。
/// </summary>
internal static class DeferredCommit
{
	private static readonly List<Profile> TraitQueue = new List<Profile>();

	private static readonly HashSet<Profile> TraitSet = new HashSet<Profile>();

	private static bool _saveDirty;

	private static bool _installed;

	internal static void Install()
	{
		if (_installed)
		{
			return;
		}
		try
		{
			GameObject go = new GameObject("deep_space_friend_book_deferred_commit");
			UnityEngine.Object.DontDestroyOnLoad(go);
			go.AddComponent<DeferredCommitDriver>();
			_installed = true;
		}
		catch (Exception ex)
		{
			Log.Warn("无法创建帧末提交器，成交写入将保持即时模式：" + ex.Message);
		}
	}

	internal static void MarkProfileChanged(Profile profile)
	{
		if (profile != null && TraitSet.Add(profile))
		{
			TraitQueue.Add(profile);
		}
		MarkPersistenceChanged();
	}

	internal static void MarkPersistenceChanged()
	{
		_saveDirty = true;
		Notebook.MarkDirty();
		if (!_installed)
		{
			Flush();
		}
	}

	internal static void Flush()
	{
		try
		{
			bool save = _saveDirty;
			if (!save && TraitQueue.Count == 0 && !Notebook.HasPendingRefresh)
			{
				return;
			}
			List<Profile> profiles = TraitQueue.Count > 0 ? new List<Profile>(TraitQueue) : null;
			TraitQueue.Clear();
			TraitSet.Clear();
			_saveDirty = false;
			if (profiles != null)
			{
				foreach (Profile profile in profiles)
				{
					try
					{
						Traits.Refresh(profile);
					}
					catch (Exception ex)
					{
						Log.Warn("帧末刷新特质失败：" + ex.Message);
					}
				}
			}
			if (save)
			{
				Registry.SaveMain();
			}
			Notebook.FlushDirty();
		}
		catch (Exception ex)
		{
			Log.Warn("帧末提交失败：" + ex.Message);
		}
	}

	internal static void Reset()
	{
		TraitQueue.Clear();
		TraitSet.Clear();
		_saveDirty = false;
	}
}

internal sealed class DeferredCommitDriver : MonoBehaviour
{
	private void LateUpdate()
	{
		DeferredCommit.Flush();
	}

	private void OnApplicationQuit()
	{
		DeferredCommit.Flush();
	}
}
