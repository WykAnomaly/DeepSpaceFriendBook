using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DeepSpaceFriendBook;

/// <summary>
/// 独立面谈气泡的左键推进组件。原版 DialogBubbleClickAdvance 会在玩家手持物品时不响应，
/// 面谈面板自身是模态推进，不应受该状态影响，所以克隆后换成这个轻量转发器。
/// </summary>
internal sealed class CommissionDialogueClick : MonoBehaviour, IPointerClickHandler
{
	internal Action Click;

	public void OnPointerClick(PointerEventData eventData)
	{
		if (eventData.button == PointerEventData.InputButton.Left)
		{
			Click?.Invoke();
		}
	}
}
