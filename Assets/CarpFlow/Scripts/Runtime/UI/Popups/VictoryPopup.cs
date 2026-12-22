using System.Collections;
using System.Collections.Generic;
using CarpFlow.Data;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Victory popup: 3-star cascade animation, gem reward display, and Continue button.
    /// </summary>
    public class VictoryPopup : UIPopup
    {
        [Header("Stars")]
        [SerializeField] private GameObject[] starEmpty;
        [SerializeField] private GameObject[] starFill;

        [Header("Reward")]
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private Transform dragonArt;
        [SerializeField] private Image dragonArtImage;
        [SerializeField] private Sprite dragon1StarSprite;
        [SerializeField] private Sprite dragon2StarSprite;
        [SerializeField] private Sprite dragon3StarSprite;

        [Header("Buttons")]
        [SerializeField] private Button continueButton;

        private int _wonLevel = 1;
        private int _earnedStars = 3;
        private int _earnedGems = 50;

        protected override void Awake()
        {
            base.Awake();
            if (continueButton != null) continueButton.onClick.AddListener(OnContinueClicked);
        }

        public void Setup(int level, int stars, int gems)
        {
            _wonLevel = level;
            _earnedStars = stars;
            _earnedGems = gems;
        }

        public void Setup(int stars, int gems)
        {
            _earnedStars = stars;
            _earnedGems = gems;
        }

        private void OnDestroy()
        {
            if (dragonArt != null) dragonArt.DOKill();
        }

        public void ApplyDragonState(int stars)
        {
            if (dragonArtImage == null && dragonArt != null)
                dragonArtImage = dragonArt.GetComponent<Image>();

            Sprite target = stars <= 1
                ? dragon1StarSprite
                : (stars == 2 ? dragon2StarSprite : dragon3StarSprite);
            if (target == null)
                target = dragon2StarSprite != null ? dragon2StarSprite : (dragon3StarSprite != null ? dragon3StarSprite : dragon1StarSprite);

            if (dragonArtImage != null && target != null)
                dragonArtImage.sprite = target;
        }

        protected override void OnShow()
        {
            base.OnShow();
            if (rewardText != null)
            {
                rewardText.text = $"+{_earnedGems}";
            }

            // Reset stars
            for (int i = 0; i < 3; i++)
            {
                if (starEmpty != null && i < starEmpty.Length) starEmpty[i].SetActive(true);
                if (starFill != null && i < starFill.Length) starFill[i].SetActive(false);
            }

            ApplyDragonState(_earnedStars);

            if (dragonArt != null)
            {
                dragonArt.DOKill();
                float startScale = _earnedStars <= 1 ? 0.8f : (_earnedStars == 2 ? 0.7f : 0.62f);
                float dur = _earnedStars >= 3 ? 0.55f : 0.48f;
                dragonArt.localScale = Vector3.one * startScale;
                dragonArt.DOScale(1f, dur).SetEase(Ease.OutBack).SetUpdate(true);
            }

            StopAllCoroutines();
            StartCoroutine(StarAnimRoutine());
        }

        private IEnumerator StarAnimRoutine()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            for (int i = 0; i < _earnedStars; i++)
            {
                if (starFill != null && i < starFill.Length)
                {
                    var star = starFill[i];
                    star.SetActive(true);
                    star.transform.localScale = Vector3.one * 1.8f;
                    star.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBounce).SetUpdate(true);
                    EventBus<VictoryStarShownEvent>.Raise(new VictoryStarShownEvent
                    {
                        starIndex = i,
                        totalStars = _earnedStars,
                    });
                }

                if (i == _earnedStars - 1 && dragonArt != null)
                {
                    float punch = _earnedStars >= 3 ? 0.14f : (_earnedStars == 2 ? 0.09f : 0.06f);
                    dragonArt.DOPunchScale(Vector3.one * punch, 0.32f, 6, 0.7f).SetUpdate(true);
                }

                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        private void OnContinueClicked()
        {
            Vector3 from = rewardText != null ? rewardText.transform.position : transform.position;
            int gems = _earnedGems;
            Close();
            if (gems > 0) CoinFlyFx.Play(from, gems);
            var prog = Services.Get<ProgressService>();
            var ads = Services.Get<AdService>();

            // Interstitial pacing
            if (prog != null && prog.ShouldShowInterstitial() && ads != null)
            {
                ads.ShowInterstitial(Placements.LevelWin, () => FinishContinue(prog));
            }
            else
            {
                FinishContinue(prog);
            }
        }

        private void FinishContinue(ProgressService prog)
        {
            var ctrl = Services.Get<GameController>();
            ctrl?.ClearBoard();

            // Check booster unlock
            var pendingBooster = prog?.ClaimPendingUnlock();
            if (pendingBooster != null)
            {
                var unlockPopup = Router.Show<BoosterUnlockPopup>();
                if (unlockPopup != null)
                {
                    unlockPopup.Setup(pendingBooster, () => CheckFishUnlockOrHome(prog));
                    return;
                }
            }

            CheckFishUnlockOrHome(prog);
        }

        private void CheckFishUnlockOrHome(ProgressService prog)
        {
            var fishSvc = Services.Get<FishCollectionService>();
            int wonLevel = _wonLevel > 0 ? _wonLevel : (prog != null ? prog.CurrentLevel - 1 : 1);
            var pendingList = fishSvc?.GetPendingUnlocksForLevel(wonLevel);

            if (pendingList != null && pendingList.Count > 0)
            {
                ShowNextPendingFish(pendingList, 0, prog);
                return;
            }

            bool showedChapterPopup = GoToHomeOrNext(prog);

            // Check rate us only if no chapter celebration/offer popup was opened
            if (!showedChapterPopup && prog != null && prog.ShouldAskRating())
            {
                Router.Show<RateUsPopup>();
            }
        }

        private void ShowNextPendingFish(List<FishDefinition> list, int index, ProgressService prog)
        {
            if (list == null || index >= list.Count)
            {
                bool showedChapterPopup = GoToHomeOrNext(prog);
                if (!showedChapterPopup && prog != null && prog.ShouldAskRating())
                {
                    Router.Show<RateUsPopup>();
                }
                return;
            }

            var fishDef = list[index];
            var fishPopup = Router.Get<FishUnlockPopup>();
            if (fishPopup != null)
            {
                fishPopup.Setup(fishDef, () =>
                {
                    // Chờ animation đóng mượt mà rồi mở tiếp popup cá tiếp theo
                    DOVirtual.DelayedCall(0.18f, () => ShowNextPendingFish(list, index + 1, prog))
                        .SetUpdate(true);
                });
                Router.Show<FishUnlockPopup>();
            }
            else
            {
                ShowNextPendingFish(list, index + 1, prog);
            }
        }

        private bool GoToHomeOrNext(ProgressService prog)
        {
            var ctrl = Services.Get<GameController>();
            bool wasChallenge = ctrl != null && ctrl.ActiveChallengeStage > 0;
            ctrl?.ClearBoard();

            int wonLevel = _wonLevel > 0 ? _wonLevel : (prog != null ? prog.CurrentLevel - 1 : 1);
            int nextLevel = prog != null ? prog.CurrentLevel : wonLevel + 1;
            bool isProgressionAdvance = !wasChallenge && nextLevel == wonLevel + 1;
            var cosSvc = Services.Get<ChapterCosmeticService>();
            int offerChapter = 0;
            bool triggeredOffer = isProgressionAdvance && cosSvc != null && cosSvc.CheckAndTriggerChapterClearOffer(wonLevel, out offerChapter);

            int pendingThemeCh = isProgressionAdvance && cosSvc != null ? cosSvc.PendingUnlockedThemeChapter : 0;
            if (pendingThemeCh <= 0 && isProgressionAdvance && cosSvc?.Config != null)
            {
                var prevCh = cosSvc.Config.GetChapterForLevel(Mathf.Max(1, wonLevel));
                var nextCh = cosSvc.Config.GetChapterForLevel(Mathf.Max(1, nextLevel));
                if (prevCh != null && nextCh != null && nextCh.chapterNumber > prevCh.chapterNumber)
                {
                    pendingThemeCh = nextCh.chapterNumber;
                }
            }

            // Defer applying the newly unlocked chapter theme until ThemeUnlockedPopup closes
            if (pendingThemeCh <= 0)
            {
                cosSvc?.SyncActiveThemeForProgress();
            }

            Router.Show<HomeScreen>();
            if (wasChallenge && FirestoreCloudService.IsNetworkAvailable())
            {
                Router.Get<HomeScreen>()?.OpenChallengeMap();
            }

            void ShowThemeUnlocked(int chapterNum)
            {
                var themePopup = Router.Get<ThemeUnlockedPopup>();
                if (themePopup != null)
                {
                    themePopup.Setup(chapterNum);
                    Router.Show<ThemeUnlockedPopup>();
                }
                else
                {
                    cosSvc?.CommitPendingChapterThemeUnlock(chapterNum);
                }
            }

            if (triggeredOffer && offerChapter > 0)
            {
                System.Action onClearClosed = pendingThemeCh > 0
                    ? () => DOVirtual.DelayedCall(0.18f, () => ShowThemeUnlocked(pendingThemeCh)).SetUpdate(true)
                    : null;
                Router.Get<ChapterClearPopup>()?.Setup(offerChapter, onClearClosed);
                Router.Show<ChapterClearPopup>();
                return true;
            }

            if (pendingThemeCh > 0)
            {
                ShowThemeUnlocked(pendingThemeCh);
                return true;
            }

            return false;
        }
    }
}
