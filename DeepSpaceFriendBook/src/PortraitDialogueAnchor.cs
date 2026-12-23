using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 记录立绘静止时的世界包围盒，供对话气泡定位。
/// 立绘播放待机浮动或后空翻时，气泡仍以这个静止位置为锚点。
/// </summary>
internal sealed class PortraitDialogueAnchor : MonoBehaviour
{
	private Bounds _restBounds;
	private bool _captured;

	internal void Capture(SpriteRenderer renderer)
	{
		if (renderer == null)
		{
			_captured = false;
			return;
		}
		_restBounds = renderer.bounds;
		_captured = true;
	}

	internal bool TryGetBounds(out Bounds bounds)
	{
		bounds = _restBounds;
		return _captured;
	}
}
