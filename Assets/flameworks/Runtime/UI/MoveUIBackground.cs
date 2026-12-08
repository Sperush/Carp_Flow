using System;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Flameworks.Runtime.UI
{
	public class MoveUIBackground : MonoBehaviour
	{
		public RectTransform background;
		public Image bgImage;// Assign the UI background with Image component in the Inspector
		public float moveSpeed = 25f; // Speed of the movement
		public float moveRange = 4000f; // Range of the movement

		private float targetAlpha; 
		private Vector2 m_direction;
		private Vector2 m_startPosition;

		private void OnValidate()
		{
			if (background == null)
			{
				background = GetComponent<RectTransform>();
			}
			if (!bgImage)
				bgImage = background.GetComponent<Image>();
			targetAlpha = bgImage ? bgImage.color.a : 1f;
			m_startPosition = background.anchoredPosition;
		}

		private void Start()
		{
			if (background == null)
			{
				Debug.LogError("Background RectTransform is not assigned.");
				return;
			}

			SetNewRandomTarget();
		}

		private void Update()
		{
			if (background == null)
				return;
			background.anchoredPosition += m_direction * (moveSpeed * Time.deltaTime);
			if (Vector2.Distance(background.anchoredPosition, m_startPosition) > moveRange)
				ResetPosition();
		}
		
		private void SetNewRandomTarget()
		{
			m_direction = Random.insideUnitCircle.normalized;
		}

		private void ResetPosition()
		{
			bgImage.DOFade(0, 0.25f).OnComplete(() =>
			{
				background.anchoredPosition = m_startPosition;
				bgImage.DOFade(targetAlpha, 0.25f);
			}); 
		}
	}

}