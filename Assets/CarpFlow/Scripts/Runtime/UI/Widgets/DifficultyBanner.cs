using System.Collections;
using CarpFlow.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Animated banner announcing HARD or SUPER HARD level difficulty before starting gameplay.
    /// </summary>
    public class DifficultyBanner : UIView
    {
        [Header("Visuals")]
        [SerializeField] private RectTransform bannerRoot;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private Image bannerBackground;

        [Header("Colors")]
        [SerializeField] private Color hardColor = new Color(0.85f, 0.25f, 0.2f, 1f);
        [SerializeField] private Color superHardColor = new Color(0.8f, 0.15f, 0.85f, 1f);

        [Header("V4 Entry Noti Visuals (Optional)")]
        [SerializeField] private Image dimScrim;
        [SerializeField] private RectTransform bannerContainer;
        [SerializeField] private Image backGlowImage;
        [SerializeField] private Image pulseOverlayImage;
        [SerializeField] private Image emblemGlowImage;
        [SerializeField] private Image emblemIconImage;
        [SerializeField] private Image fishAuraImage;
        [SerializeField] private Image impactRaysImage;
        [SerializeField] private RectTransform fishRoot;

        [Header("V4 Tier Sprites")]
        [SerializeField] private Sprite hardBannerSprite;
        [SerializeField] private Sprite superHardBannerSprite;
        [SerializeField] private Sprite hardBackGlowSprite;
        [SerializeField] private Sprite superHardBackGlowSprite;
        [SerializeField] private Sprite hardEmblemGlowSprite;
        [SerializeField] private Sprite superHardEmblemGlowSprite;
        [SerializeField] private Sprite hardEmblemIconSprite;
        [SerializeField] private Sprite superHardEmblemIconSprite;
        [SerializeField] private Sprite hardFishAuraSprite;
        [SerializeField] private Sprite superHardFishAuraSprite;
        [SerializeField] private Sprite hardImpactRaysSprite;
        [SerializeField] private Sprite superHardImpactRaysSprite;
        [SerializeField] private Vector2 hardEmblemSize = new Vector2(114f, 114f);
        [SerializeField] private Vector2 superHardEmblemSize = new Vector2(114f, 149f);
        [SerializeField] private Color hardPulseColor = new Color(1f, 0.92f, 0.65f, 1f);
        [SerializeField] private Color superHardPulseColor = new Color(1f, 0.78f, 1f, 1f);
        [SerializeField] private float dimTargetAlpha = 0.58f;
        [SerializeField] private float holdDuration = 2.25f;

        private Coroutine _hideRoutine;
        private Sequence _entrySeq;
        private Sequence _pulseSeq;
        private Sequence _exitSeq;
        private LevelDifficulty _activeDifficulty = LevelDifficulty.Hard;

        public bool IsPulsing => _pulseSeq != null && _pulseSeq.IsActive();

        private void OnDisable()
        {
            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
                _hideRoutine = null;
            }
            KillAllAnimations();
        }

        public void ApplyVisuals(LevelDifficulty difficulty)
        {
            bool isSuperHard = difficulty == LevelDifficulty.SuperHard;
            _activeDifficulty = isSuperHard ? LevelDifficulty.SuperHard : LevelDifficulty.Hard;

            if (titleLabel != null)
            {
                var manager = Localization.LocalizationManager.Instance;
                string diffKey = isSuperHard ? "ui.difficulty.super_hard" : "ui.difficulty.hard";
                string fallback = isSuperHard
                    ? "SUPER HARD"
                    : (bannerContainer != null ? "HARD LEVEL" : "HARD");
                titleLabel.text = manager != null ? manager.Get(diffKey, fallback) : fallback;
                manager?.ApplyFontAndMaterial(titleLabel, bannerContainer != null ? true : (bool?)null);
                titleLabel.color = isSuperHard ? superHardColor : hardColor;
            }

            if (bannerBackground != null)
            {
                var spr = isSuperHard ? superHardBannerSprite : hardBannerSprite;
                if (spr != null) bannerBackground.sprite = spr;
            }
            if (backGlowImage != null)
            {
                var spr = isSuperHard ? superHardBackGlowSprite : hardBackGlowSprite;
                if (spr != null) backGlowImage.sprite = spr;
            }
            if (emblemGlowImage != null)
            {
                var spr = isSuperHard ? superHardEmblemGlowSprite : hardEmblemGlowSprite;
                if (spr != null) emblemGlowImage.sprite = spr;
            }
            if (emblemIconImage != null)
            {
                var spr = isSuperHard ? superHardEmblemIconSprite : hardEmblemIconSprite;
                if (spr != null) emblemIconImage.sprite = spr;
                if (bannerContainer != null)
                    emblemIconImage.rectTransform.sizeDelta = isSuperHard ? superHardEmblemSize : hardEmblemSize;
            }
            if (fishAuraImage != null)
            {
                var spr = isSuperHard ? superHardFishAuraSprite : hardFishAuraSprite;
                if (spr != null) fishAuraImage.sprite = spr;
            }
            if (impactRaysImage != null)
            {
                var spr = isSuperHard ? superHardImpactRaysSprite : hardImpactRaysSprite;
                if (spr != null) impactRaysImage.sprite = spr;
            }
            if (pulseOverlayImage != null)
            {
                var pc = isSuperHard ? superHardPulseColor : hardPulseColor;
                pulseOverlayImage.color = new Color(pc.r, pc.g, pc.b, 0f);
            }
        }

        public void ShowDifficulty(LevelDifficulty difficulty)
        {
            if (difficulty != LevelDifficulty.Hard && difficulty != LevelDifficulty.SuperHard) return;

            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
                _hideRoutine = null;
            }
            KillAllAnimations();

            Show();
            if (Group != null)
            {
                Group.interactable = false;
                Group.blocksRaycasts = false;
                if (bannerContainer != null)
                {
                    Group.DOKill();
                    Group.alpha = 1f;
                }
            }

            ApplyVisuals(difficulty);

            if (bannerContainer != null)
            {
                PlayV4EntryAndPulse(difficulty == LevelDifficulty.SuperHard);
            }
            else if (bannerBackground != null)
            {
                bannerBackground.rectTransform.DOKill();
                bannerBackground.rectTransform.pivot = new Vector2(0, 0.5f);
                bannerBackground.rectTransform.localScale = new Vector3(0f, 1f, 1f);
                bannerBackground.rectTransform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true);
            }

            EventBus<DifficultyAlertShownEvent>.Raise(new DifficultyAlertShownEvent { difficulty = difficulty });
            _hideRoutine = StartCoroutine(AutoDismissRoutine());
        }

        public void DismissImmediate()
        {
            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
                _hideRoutine = null;
            }
            KillAllAnimations();
            ResetVisualTransforms();
            HideImmediate();
        }

        private void PlayV4EntryAndPulse(bool isSuperHard)
        {
            ResetVisualTransforms();

            if (dimScrim != null)
            {
                var c = dimScrim.color;
                dimScrim.color = new Color(c.r, c.g, c.b, 0f);
            }

            bannerContainer.localScale = new Vector3(1.06f, 0.05f, 1f);
            if (emblemIconImage != null) emblemIconImage.rectTransform.localScale = Vector3.one * 0.82f;
            if (fishRoot != null) fishRoot.localScale = Vector3.one * 0.82f;

            _entrySeq = DOTween.Sequence().SetUpdate(true);
            if (dimScrim != null)
                _entrySeq.Join(dimScrim.DOFade(dimTargetAlpha, 0.22f).SetEase(Ease.OutQuad));
            _entrySeq.Join(bannerContainer.DOScale(Vector3.one, 0.34f).SetEase(Ease.OutBack));
            if (emblemIconImage != null)
                _entrySeq.Join(emblemIconImage.rectTransform.DOScale(1f, 0.30f).SetDelay(0.08f).SetEase(Ease.OutBack));
            if (fishRoot != null)
                _entrySeq.Join(fishRoot.DOScale(1f, 0.30f).SetDelay(0.08f).SetEase(Ease.OutBack));
            _entrySeq.OnComplete(() =>
            {
                _entrySeq = null;
                StartGentlePulse(isSuperHard);
            });
        }

        private void StartGentlePulse(bool isSuperHard)
        {
            _pulseSeq?.Kill();
            var pc = isSuperHard ? superHardPulseColor : hardPulseColor;

            _pulseSeq = DOTween.Sequence().SetUpdate(true);
            if (pulseOverlayImage != null)
            {
                pulseOverlayImage.color = new Color(pc.r, pc.g, pc.b, 0.02f);
                _pulseSeq.Join(pulseOverlayImage.DOFade(0.28f, 0.42f).SetEase(Ease.InOutSine));
            }
            if (backGlowImage != null)
            {
                SetGraphicAlpha(backGlowImage, 0.62f);
                _pulseSeq.Join(backGlowImage.DOFade(1f, 0.42f).SetEase(Ease.InOutSine));
            }
            if (emblemGlowImage != null)
            {
                SetGraphicAlpha(emblemGlowImage, 0.55f);
                _pulseSeq.Join(emblemGlowImage.DOFade(1f, 0.42f).SetEase(Ease.InOutSine));
            }
            if (fishAuraImage != null)
            {
                SetGraphicAlpha(fishAuraImage, 0.58f);
                _pulseSeq.Join(fishAuraImage.DOFade(1f, 0.42f).SetEase(Ease.InOutSine));
            }
            if (impactRaysImage != null)
            {
                impactRaysImage.rectTransform.localScale = Vector3.one;
                _pulseSeq.Join(impactRaysImage.rectTransform.DOScale(1.09f, 0.42f).SetEase(Ease.InOutSine));
            }
            if (bannerContainer != null)
            {
                bannerContainer.localScale = Vector3.one;
                _pulseSeq.Join(bannerContainer.DOScale(new Vector3(1.012f, 1.032f, 1f), 0.42f).SetEase(Ease.InOutSine));
            }
            _pulseSeq.SetLoops(-1, LoopType.Yoyo);
        }

        private IEnumerator AutoDismissRoutine()
        {
            yield return new WaitForSecondsRealtime(holdDuration);
            _hideRoutine = null;

            _entrySeq?.Kill();
            _entrySeq = null;
            _pulseSeq?.Kill();
            _pulseSeq = null;

            if (bannerContainer != null)
            {
                _exitSeq = DOTween.Sequence().SetUpdate(true);
                if (pulseOverlayImage != null)
                    _exitSeq.Join(pulseOverlayImage.DOFade(0f, 0.14f));
                if (dimScrim != null)
                    _exitSeq.Join(dimScrim.DOFade(0f, 0.24f).SetEase(Ease.InQuad));
                if (Group != null)
                    _exitSeq.Join(Group.DOFade(0f, 0.24f).SetEase(Ease.InQuad));
                _exitSeq.Join(bannerContainer.DOScale(new Vector3(1.04f, 0.02f, 1f), 0.24f).SetEase(Ease.InBack));
                _exitSeq.OnComplete(() =>
                {
                    _exitSeq = null;
                    ResetVisualTransforms();
                    HideImmediate();
                });
            }
            else if (bannerBackground != null)
            {
                bannerBackground.rectTransform.pivot = new Vector2(0, 0.5f);
                bannerBackground.rectTransform.DOScale(new Vector3(0f, 1f, 1f), 0.3f).SetEase(Ease.InBack).SetUpdate(true).OnComplete(Hide);
            }
            else
            {
                Hide();
            }
        }

        private void KillAllAnimations()
        {
            _entrySeq?.Kill();
            _entrySeq = null;
            _pulseSeq?.Kill();
            _pulseSeq = null;
            _exitSeq?.Kill();
            _exitSeq = null;

            if (Group != null) Group.DOKill();
            if (dimScrim != null) dimScrim.DOKill();
            if (bannerContainer != null) bannerContainer.DOKill();
            if (bannerBackground != null) bannerBackground.rectTransform.DOKill();
            if (pulseOverlayImage != null) pulseOverlayImage.DOKill();
            if (backGlowImage != null) backGlowImage.DOKill();
            if (emblemGlowImage != null) emblemGlowImage.DOKill();
            if (emblemIconImage != null) emblemIconImage.rectTransform.DOKill();
            if (fishAuraImage != null) fishAuraImage.DOKill();
            if (impactRaysImage != null) impactRaysImage.rectTransform.DOKill();
            if (fishRoot != null) fishRoot.DOKill();
        }

        private void ResetVisualTransforms()
        {
            if (bannerContainer != null) bannerContainer.localScale = Vector3.one;
            if (emblemIconImage != null) emblemIconImage.rectTransform.localScale = Vector3.one;
            if (fishRoot != null) fishRoot.localScale = Vector3.one;
            if (impactRaysImage != null) impactRaysImage.rectTransform.localScale = Vector3.one;
            if (backGlowImage != null) SetGraphicAlpha(backGlowImage, 1f);
            if (emblemGlowImage != null) SetGraphicAlpha(emblemGlowImage, 1f);
            if (fishAuraImage != null) SetGraphicAlpha(fishAuraImage, 1f);
            if (pulseOverlayImage != null)
            {
                var pc = _activeDifficulty == LevelDifficulty.SuperHard ? superHardPulseColor : hardPulseColor;
                pulseOverlayImage.color = new Color(pc.r, pc.g, pc.b, 0f);
            }
            if (dimScrim != null) SetGraphicAlpha(dimScrim, dimTargetAlpha);
        }

        private static void SetGraphicAlpha(Graphic g, float alpha)
        {
            var c = g.color;
            c.a = alpha;
            g.color = c;
        }
    }
}
