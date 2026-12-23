using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 把客户气泡放到场景立绘不透明区域从下数 1/3 的屏幕高度。
/// 只负责移动传入的矩形，不依赖 PlayerStore / currentClientInstance。
/// </summary>
internal static class DialogueBubbleGeometry
{
	// 客户气泡正文顶边对齐立绘不透明区域从下数 1/3 的高度。
	private const float VisibleHeightRatio = 1f / 3f;

	private const float MarginXRatio = 0.015f;

	private const float MarginTopRatio = 0.03f;

	private const float MarginBottomRatio = 0.03f;

	internal static Camera ResolveWorldCamera()
	{
		Camera camera = Camera.main;
		if (camera != null && camera.isActiveAndEnabled)
		{
			return camera;
		}
		Camera best = null;
		Camera[] all = Camera.allCameras;
		for (int i = 0; i < all.Length; i++)
		{
			Camera candidate = all[i];
			if (candidate != null && candidate.isActiveAndEnabled && (best == null || candidate.depth > best.depth))
			{
				best = candidate;
			}
		}
		return best;
	}

	internal static Rect GetScreenRect(RectTransform rect, Camera uiCamera)
	{
		Vector3[] corners = new Vector3[4];
		rect.GetWorldCorners(corners);
		float xMin = float.MaxValue;
		float xMax = float.MinValue;
		float yMin = float.MaxValue;
		float yMax = float.MinValue;
		for (int i = 0; i < 4; i++)
		{
			Vector2 point = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[i]);
			xMin = Mathf.Min(xMin, point.x);
			xMax = Mathf.Max(xMax, point.x);
			yMin = Mathf.Min(yMin, point.y);
			yMax = Mathf.Max(yMax, point.y);
		}
		return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
	}

	internal static bool TryMove(RectTransform bubble, RectTransform name, Transform portrait)
	{
		if (bubble == null || portrait == null)
		{
			return false;
		}
		SpriteRenderer renderer = portrait.GetComponent<SpriteRenderer>();
		if (renderer == null || renderer.sprite == null)
		{
			return false;
		}
		Camera worldCamera = ResolveWorldCamera();
		if (worldCamera == null)
		{
			return false;
		}
		RectTransform parentRect = bubble.parent as RectTransform;
		Canvas canvas = bubble.GetComponentInParent<Canvas>();
		if (parentRect == null || canvas == null)
		{
			return false;
		}
		Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
		float screenWidth = Screen.width;
		float screenHeight = Screen.height;
		if (screenWidth <= 0f || screenHeight <= 0f)
		{
			return false;
		}
		Rect group = GetScreenRect(bubble, uiCamera);
		Rect bubbleRect = group;
		if (name != null && name.gameObject.activeInHierarchy)
		{
			Rect nameRect = GetScreenRect(name, uiCamera);
			group = Rect.MinMaxRect(Mathf.Min(group.xMin, nameRect.xMin), Mathf.Min(group.yMin, nameRect.yMin), Mathf.Max(group.xMax, nameRect.xMax), Mathf.Max(group.yMax, nameRect.yMax));
		}
		if (group.width <= 0.5f || group.height <= 0.5f)
		{
			return false;
		}
		Bounds bounds = renderer.bounds;
		PortraitDialogueAnchor fixedAnchor = portrait.GetComponent<PortraitDialogueAnchor>();
		if (fixedAnchor != null && fixedAnchor.TryGetBounds(out Bounds fixedBounds))
		{
			bounds = fixedBounds;
		}
		float topFraction = 0f;
		float bottomFraction = 0f;
		if (!PortraitAlpha.TryGetOpaqueRange(renderer.sprite, out topFraction, out bottomFraction))
		{
			topFraction = 0f;
			bottomFraction = 0f;
		}
		float opaqueBottomWorldY = bounds.min.y + bounds.size.y * bottomFraction;
		float opaqueTopWorldY = bounds.max.y - bounds.size.y * topFraction;
		if (opaqueTopWorldY <= opaqueBottomWorldY + 0.0001f)
		{
			opaqueBottomWorldY = bounds.min.y;
			opaqueTopWorldY = bounds.max.y;
		}
		Vector3 centerWorld = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z);
		Vector3 bottomWorld = new Vector3(bounds.center.x, opaqueBottomWorldY, bounds.center.z);
		Vector3 topWorld = new Vector3(bounds.center.x, opaqueTopWorldY, bounds.center.z);
		Vector3 centerScreen3 = worldCamera.WorldToScreenPoint(centerWorld);
		Vector3 bottomScreen3 = worldCamera.WorldToScreenPoint(bottomWorld);
		Vector3 topScreen3 = worldCamera.WorldToScreenPoint(topWorld);
		if (centerScreen3.z <= 0f || bottomScreen3.z <= 0f || topScreen3.z <= 0f)
		{
			return false;
		}
		float portraitCenterX = centerScreen3.x;
		float visibleBottomY = Mathf.Min(bottomScreen3.y, topScreen3.y);
		float visibleTopY = Mathf.Max(bottomScreen3.y, topScreen3.y);
		float visibleHeight = visibleTopY - visibleBottomY;
		if (visibleHeight <= 0.5f)
		{
			return false;
		}
		float anchorY = visibleBottomY + visibleHeight * VisibleHeightRatio;
		float marginX = screenWidth * MarginXRatio;
		float marginTop = screenHeight * MarginTopRatio;
		float marginBottom = screenHeight * MarginBottomRatio;
		float halfGroup = group.width * 0.5f;
		float minX = marginX + halfGroup;
		float maxX = screenWidth - marginX - halfGroup;
		float targetCenterX;
		if (minX > maxX)
		{
			targetCenterX = screenWidth * 0.5f;
		}
		else
		{
			targetCenterX = Mathf.Clamp(portraitCenterX, minX, maxX);
		}
		float minTop = marginBottom + group.height;
		float maxTop = screenHeight - marginTop;
		float bubbleTopOffset = Mathf.Max(0f, group.yMax - bubbleRect.yMax);
		float targetTopY;
		if (minTop > maxTop)
		{
			targetTopY = maxTop;
		}
		else
		{
			targetTopY = Mathf.Clamp(anchorY + bubbleTopOffset, minTop, maxTop);
		}
		float targetCenterY = targetTopY - group.height * 0.5f;
		float minCenterY = marginBottom + group.height * 0.5f;
		float maxCenterY = screenHeight - marginTop - group.height * 0.5f;
		if (minCenterY <= maxCenterY)
		{
			targetCenterY = Mathf.Clamp(targetCenterY, minCenterY, maxCenterY);
		}
		else
		{
			targetCenterY = screenHeight * 0.5f;
		}
		Vector2 targetCenterScreen = new Vector2(targetCenterX, targetCenterY);
		if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, group.center, uiCamera, out Vector3 currentWorld))
		{
			return false;
		}
		if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, targetCenterScreen, uiCamera, out Vector3 targetWorld))
		{
			return false;
		}
		Vector3 delta = targetWorld - currentWorld;
		delta.z = 0f;
		bubble.position += delta;
		if (name != null)
		{
			name.position += delta;
		}
		return true;
	}
}
