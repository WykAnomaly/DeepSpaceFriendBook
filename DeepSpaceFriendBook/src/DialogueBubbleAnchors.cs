using System;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 让仍在原版 DialogUIManager 里显示的店外对话，气泡和名字牌跟随说话人立绘。
/// 会客室面谈等独立面谈层不会使用原版气泡对象。
/// </summary>
internal static class DialogueBubbleAnchors
{
	private static bool _installed;

	internal static void Install()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		try
		{
			GameObject obj = new GameObject("dsfb_dialogue_bubble_anchor_driver");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			obj.AddComponent<DialogueBubbleAnchorDriver>();
		}
		catch (Exception ex)
		{
			Log.Warn("创建对话气泡定位器失败：" + ex.Message);
		}
	}
}

internal sealed class DialogueBubbleAnchorDriver : MonoBehaviour
{
	private const float PortraitRetrySeconds = 0.25f;

	private DialogUIManager _manager;

	private RectTransform _clientRect;

	private RectTransform _nameRect;

	private bool _baseCaptured;

	private Vector3 _clientBaseLocal;

	private Vector3 _nameBaseLocal;

	private string _cachedProfileId = "";

	private Transform _cachedPortrait;

	private float _nextPortraitLookup;

	private bool _errorLogged;

	private void LateUpdate()
	{
		try
		{
			Tick();
			_errorLogged = false;
		}
		catch (Exception ex)
		{
			ResetBubbles();
			if (!_errorLogged)
			{
				_errorLogged = true;
				Log.Warn("更新对话气泡位置失败：" + ex.Message);
			}
		}
	}

	private void Tick()
	{
		DialogUIManager dialog = DialogUIManager.Instance;
		if (!ReferenceEquals(dialog, _manager))
		{
			ResetBubbles();
			_manager = dialog;
			_clientRect = null;
			_nameRect = null;
			_cachedProfileId = "";
			_cachedPortrait = null;
			_nextPortraitLookup = 0f;
		}
		if (dialog == null || dialog.currentDialog == null)
		{
			ResetBubbles();
			return;
		}
		if (!Settings.OffstoreBubbleAnchor)
		{
			ResetBubbles();
			return;
		}
		if (_clientRect == null && dialog.clientBubble != null)
		{
			_clientRect = dialog.clientBubble.transform as RectTransform;
		}
		if (_nameRect == null && dialog.clientNameBubble != null)
		{
			_nameRect = dialog.clientNameBubble.transform as RectTransform;
		}
		if (_clientRect == null)
		{
			ResetBubbles();
			return;
		}
		bool playerBubbleActive = dialog.playerBubble != null && dialog.playerBubble.gameObject.activeInHierarchy;
		bool clientBubbleActive = dialog.clientBubble != null && dialog.clientBubble.gameObject.activeInHierarchy;
		if (!clientBubbleActive || playerBubbleActive)
		{
			ResetBubbles();
			return;
		}
		Transform portrait = ResolvePortrait(ResolveProfileId());
		if (portrait == null || !AnchorToPortrait(portrait))
		{
			ResetBubbles();
		}
	}

	private string ResolveProfileId()
	{
		StoreClientInstance current = PlayerStore.Instance != null ? PlayerStore.Instance.currentClientInstance : null;
		StoreClient blueprint = current != null ? current.GetClientBlueprint() : null;
		if (blueprint == null)
		{
			return "";
		}
		string identifier = blueprint.identifier ?? "";
		if (identifier.StartsWith("dsfb_c_", StringComparison.Ordinal))
		{
			return identifier.Substring("dsfb_c_".Length);
		}
		if (identifier.StartsWith("dsfb_shop_", StringComparison.Ordinal))
		{
			return identifier.Substring("dsfb_shop_".Length);
		}
		return "";
	}

	private Transform ResolvePortrait(string profileId)
	{
		if (string.IsNullOrEmpty(profileId))
		{
			_cachedProfileId = "";
			_cachedPortrait = null;
			return null;
		}
		if (!string.Equals(profileId, _cachedProfileId, StringComparison.Ordinal))
		{
			_cachedProfileId = profileId;
			_cachedPortrait = null;
			_nextPortraitLookup = 0f;
		}
		if (_cachedPortrait != null && _cachedPortrait.gameObject.activeInHierarchy)
		{
			return _cachedPortrait;
		}
		float now = Time.unscaledTime;
		if (_cachedPortrait == null && now < _nextPortraitLookup)
		{
			return null;
		}
		GameObject portrait = GameObject.Find("dsfb_home_portrait_" + profileId);
		if (portrait == null)
		{
			portrait = GameObject.Find("dsfb_visit_portrait_" + profileId);
		}
		_cachedPortrait = portrait != null ? portrait.transform : null;
		_nextPortraitLookup = _cachedPortrait == null ? now + PortraitRetrySeconds : 0f;
		return _cachedPortrait;
	}

	private bool AnchorToPortrait(Transform portrait)
	{
		if (!_baseCaptured)
		{
			_clientBaseLocal = _clientRect.localPosition;
			if (_nameRect != null)
			{
				_nameBaseLocal = _nameRect.localPosition;
			}
			_baseCaptured = true;
		}
		return DialogueBubbleGeometry.TryMove(_clientRect, _nameRect, portrait);
	}

	private void ResetBubbles()
	{
		if (!_baseCaptured)
		{
			return;
		}
		if (_clientRect != null)
		{
			_clientRect.localPosition = _clientBaseLocal;
		}
		if (_nameRect != null)
		{
			_nameRect.localPosition = _nameBaseLocal;
		}
		_baseCaptured = false;
	}
}
