using System.Collections;
using UnityEngine;

namespace DeepSpaceFriendBook;

/// <summary>
/// 继承原版 IdleAnimator，在普通待机浮动之外提供成交时的后空翻表演。
/// </summary>
internal sealed class BackflipIdleAnimator : IdleAnimator
{
	private static readonly System.Random RandomSource = new System.Random();
	private const float IdleAmplitudeRatio = 0.005f;
	private const float JumpHeightRatio = 0.12f;
	private const float AnticipationTime = 0.14f;
	private const float FlightTime = 0.85f;
	private const float LandingTime = 0.20f;

	private float _jumpHeight;
	private bool _flipping;

	internal void ConfigureIdle(float portraitHeight, float parentScaleY)
	{
		float scale = Mathf.Max(0.0001f, Mathf.Abs(parentScaleY));
		axis = Vector3.up;
		amplitude = portraitHeight * IdleAmplitudeRatio / scale;
		frequency = Mathf.Lerp(0.55f, 0.85f, (float)RandomSource.NextDouble());
		_jumpHeight = portraitHeight * JumpHeightRatio / scale;
		Play();
	}

	internal void PlayBackflip()
	{
		if (_flipping || !isActiveAndEnabled || !IdleAnimator.GloballyEnabled)
		{
			return;
		}
		Stop();
		_flipping = true;
		StartCoroutine(BackflipRoutine());
	}

	private IEnumerator BackflipRoutine()
	{
		Vector3 basePosition = transform.localPosition;
		Quaternion baseRotation = transform.localRotation;
		Vector3 baseScale = transform.localScale;

		// 先屈膝蓄力，再起跳；蓄力脉冲结束时回到原点，避免起飞瞬间位置跳变。
		float t = 0f;
		while (t < AnticipationTime)
		{
			t += Time.deltaTime;
			float u = Mathf.Clamp01(t / AnticipationTime);
			float dip = Mathf.Sin(u * Mathf.PI);
			transform.localPosition = basePosition - Vector3.up * (_jumpHeight * 0.06f * dip);
			transform.localScale = new Vector3(baseScale.x * (1f + 0.05f * dip), baseScale.y * (1f - 0.08f * dip), baseScale.z);
			yield return null;
		}

		// 向上跳起并绕屏幕平面转一整圈；空中收拢身体，落地后弹一下。
		t = 0f;
		while (t < FlightTime)
		{
			t += Time.deltaTime;
			float u = Mathf.Clamp01(t / FlightTime);
			float eased = Mathf.SmoothStep(0f, 1f, u);
			float tuck = Mathf.Sin(u * Mathf.PI);
			transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, -360f * eased);
			transform.localPosition = basePosition + Vector3.up * (_jumpHeight * tuck);
			transform.localScale = new Vector3(baseScale.x * (1f - 0.18f * tuck), baseScale.y * (1f - 0.12f * tuck), baseScale.z);
			yield return null;
		}

		t = 0f;
		while (t < LandingTime)
		{
			t += Time.deltaTime;
			float u = Mathf.Clamp01(t / LandingTime);
			float bounce = Mathf.Sin(u * Mathf.PI);
			transform.localRotation = baseRotation;
			transform.localPosition = basePosition - Vector3.up * (_jumpHeight * 0.08f * bounce);
			transform.localScale = new Vector3(baseScale.x * (1f + 0.10f * bounce), baseScale.y * (1f - 0.12f * bounce), baseScale.z);
			yield return null;
		}

		transform.localPosition = basePosition;
		transform.localRotation = baseRotation;
		transform.localScale = baseScale;
		_flipping = false;
		Play();
	}
}
