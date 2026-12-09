using System.Collections;
using System.Text;
using CarpFlow.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    public enum ChestKind
    {
        Silver, // Chest1
        Bronze, // Chest2
    }

    /// <summary>
    /// Chest opening popup. The 3D chest is rendered into a RawImage by a dedicated camera.
    /// Flow: Idle --isOpen--> Intro --> Open (holds last frame) --isClaim--> Pickup --> Idle.
    /// When EpicChest_Open_ANIM finishes, <see cref="itemShow"/> is activated and the Claim button appears.
    /// </summary>
    public class OpenChestPopup : UIPopup
    {
        private static readonly int OpenTrigger = Animator.StringToHash("isOpen");
        private static readonly int ClaimTrigger = Animator.StringToHash("isClaim");
        private static readonly int OpenState = Animator.StringToHash("EpicChest_Open_ANIM");
        private static readonly int IdleState = Animator.StringToHash("EpicChest_Idle_ANIM");

        [Header("3D Chests (CameraRender/OpenChest)")]
        [Tooltip("Optional: render camera, only enabled while the popup is open.")]
        [SerializeField] private GameObject chestCamera;
        [Tooltip("Chest1 root (silver).")]
        [SerializeField] private GameObject silverChestRoot;
        [SerializeField] private Animator silverChestAnimator;
        [SerializeField] private SpriteRenderer silverChestItemRenderer;
        [Tooltip("Chest2 root (bronze).")]
        [SerializeField] private GameObject bronzeChestRoot;
        [SerializeField] private Animator bronzeChestAnimator;
        [SerializeField] private SpriteRenderer bronzeChestItemRenderer;

        [Header("UI")]
        [SerializeField] private GameObject itemShow;
        [SerializeField] private Image itemShowImage;
        [SerializeField] private TMP_Text itemNameText;
        [SerializeField] private TMP_Text itemCountText;
        [SerializeField] private Button claimButton;
        [Tooltip("Fallback sprite for Gems reward.")]
        [SerializeField] private Sprite gemSprite;

        [Tooltip("Safety timeout (seconds) for each animation wait.")]
        [SerializeField] private float animTimeout = 5f;
        [Tooltip("ItemShow UI replaces the 3D ItemList once it has flown up to this scale during the Open clip.")]
        [SerializeField] private float itemPeakScale = 1.2f;

        private ChestKind _kind;
        private Reward[] _rewards;
        private Animator _anim;
        private bool _claimable;
        private Coroutine _routine;
        private Vector2 _itemShowBasePos;
        private bool _itemShowBasePosCached;
        private Sequence _itemShowBobSequence;

        private static GameObject _cameraRenderRoot;
        private static GameObject _chest1CameraGo;
        private static GameObject _chest2CameraGo;
        private static GameObject _openChestCameraGo;
        private static bool _camerasConfigured;
        private static bool _shopChestCamerasRequested;

        protected override void Awake()
        {
            base.Awake();
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
            CacheItemShowBasePos();
            EnsureChestRenderCamerasReady();
            if (!_shopChestCamerasRequested)
            {
                SetShopChestCamerasActive(false);
            }
            if (chestCamera != null && !IsVisible) chestCamera.SetActive(false);
        }

        private void CacheItemShowBasePos()
        {
            if (itemShow != null && !_itemShowBasePosCached)
            {
                var rt = itemShow.GetComponent<RectTransform>();
                if (rt != null)
                {
                    _itemShowBasePos = rt.anchoredPosition;
                    _itemShowBasePosCached = true;
                }
            }
        }

        private void OnEnable()
        {
            Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            ApplyFonts();
        }

        private void OnDisable()
        {
            Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string code)
        {
            if (gameObject.activeInHierarchy)
            {
                FillItems();
            }
            ApplyFonts();
        }

        private void ApplyFonts()
        {
            var manager = Localization.LocalizationManager.Instance;
            if (manager == null) return;
            if (itemNameText != null) manager.ApplyFontAndMaterial(itemNameText);
            if (itemCountText != null) manager.ApplyFontAndMaterial(itemCountText);
            if (claimButton != null)
            {
                var claimText = claimButton.GetComponentInChildren<TMP_Text>();
                if (claimText != null) manager.ApplyFontAndMaterial(claimText);
            }
        }

        /// <summary>Call before <see cref="UIView.Show"/>. Rewards are only displayed (already granted by the shop).</summary>
        public void Setup(ChestKind kind, Reward[] rewards)
        {
            _kind = kind;
            _rewards = rewards;
        }

        protected override void OnShow()
        {
            base.OnShow();
            _claimable = false;
            if (itemShow != null) itemShow.SetActive(false);
            if (claimButton != null) claimButton.gameObject.SetActive(false);
            FillItems();

            if (chestCamera != null) chestCamera.SetActive(true);
            bool silver = _kind == ChestKind.Silver;
            SetChestActive(silverChestRoot, silverChestAnimator, silver);
            SetChestActive(bronzeChestRoot, bronzeChestAnimator, !silver);
            EnsureChestRenderCamerasReady();
            _anim = silver ? silverChestAnimator : bronzeChestAnimator;

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(OpenRoutine());
        }

        protected override void OnHide()
        {
            KillItemShowBob();
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            SetChestActive(silverChestRoot, silverChestAnimator, false);
            SetChestActive(bronzeChestRoot, bronzeChestAnimator, false);
            if (chestCamera != null) chestCamera.SetActive(false);
            base.OnHide();
        }

        private static void SetChestActive(GameObject root, Animator anim, bool active)
        {
            var go = root != null ? root : (anim != null ? anim.transform.parent?.gameObject : null);
            if (go != null) go.SetActive(active);
        }

        private IEnumerator OpenRoutine()
        {
            if (_anim == null)
            {
                ShowItems();
                yield break;
            }

            // Popups may pause the game (timeScale 0) – keep the chest animating regardless.
            _anim.updateMode = AnimatorUpdateMode.UnscaledTime;
            _anim.Rebind();
            _anim.Update(0f);
            _anim.ResetTrigger(ClaimTrigger);
            yield return null;
            _anim.SetTrigger(OpenTrigger);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_CHEST_OPEN_SEQ);

            // Swap to the ItemShow UI the moment the 3D item reaches its peak (scale ~1.2) so there is no gap
            // between ItemList being switched off at the end of EpicChest_Open_ANIM and the UI appearing.
            // Falls back to the end of the clip (it is not looping, so it holds its last frame).
            var itemList = FindItemList(_anim);
            float t = 0f;
            while (t < animTimeout)
            {
                var info = _anim.GetCurrentAnimatorStateInfo(0);
                bool inOpen = info.shortNameHash == OpenState && !_anim.IsInTransition(0);
                if (inOpen && itemList != null && itemList.activeInHierarchy && itemList.transform.localScale.x >= itemPeakScale) break;
                if (inOpen && info.normalizedTime >= 1f) break;
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }

            ShowItems();
            _routine = null;
        }

        private void ShowItems()
        {
            if (itemShow != null)
            {
                itemShow.SetActive(true);
                StartItemShowBob();
            }
            if (claimButton != null) claimButton.gameObject.SetActive(true);
            _claimable = true;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
        }

        private void StartItemShowBob()
        {
            if (itemShow == null) return;
            var rt = itemShow.GetComponent<RectTransform>();
            if (rt == null) return;

            CacheItemShowBasePos();
            KillItemShowBob();

            rt.anchoredPosition = _itemShowBasePos;
            rt.localScale = Vector3.one;

            // Nhún lên xuống nhịp nhàng ngay từ kích thước tự nhiên (không phóng to dần để nối tiếp mượt mà với 3D item)
            rt.DOAnchorPosY(_itemShowBasePos.y + 16f, 0.65f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);

            rt.DOScale(new Vector3(1.04f, 0.96f, 1f), 0.65f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void KillItemShowBob()
        {
            if (_itemShowBobSequence != null)
            {
                _itemShowBobSequence.Kill();
                _itemShowBobSequence = null;
            }
            if (itemShow != null)
            {
                var rt = itemShow.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.DOKill();
                    if (_itemShowBasePosCached)
                    {
                        rt.anchoredPosition = _itemShowBasePos;
                    }
                    rt.localScale = Vector3.one;
                }
            }
        }

        public void FillItems()
        {
            var manager = Localization.LocalizationManager.Instance;
            if (_rewards == null || _rewards.Length == 0)
            {
                if (itemNameText != null) itemNameText.text = string.Empty;
                if (itemCountText != null) itemCountText.text = string.Empty;
                return;
            }

            var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;
            var names = new StringBuilder();
            var counts = new StringBuilder();
            for (int i = 0; i < _rewards.Length; i++)
            {
                var r = _rewards[i];
                if (i > 0) { names.Append('\n'); counts.Append('\n'); }
                var def = r.IsBooster && boosters != null ? boosters.Get(r.Booster) : null;
                string rawName = def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName : r.type.ToString();
                string localizedName = manager != null ? manager.Get(rawName) : rawName;
                names.Append(localizedName);
                counts.Append(r.IsBooster ? $"x{r.amount}" : $"+{r.amount}");
            }
            Sprite icon = CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(gemSprite);
            var firstReward = _rewards[0];
            if (firstReward.IsBooster && boosters != null)
            {
                var def = boosters.Get(firstReward.Booster);
                if (def != null && def.icon != null) icon = def.icon;
            }

            if (itemShowImage != null)
            {
                itemShowImage.sprite = icon;
                itemShowImage.enabled = icon != null;
            }
            if (silverChestItemRenderer != null)
            {
                silverChestItemRenderer.sprite = icon;
                silverChestItemRenderer.enabled = icon != null;
            }
            if (bronzeChestItemRenderer != null)
            {
                bronzeChestItemRenderer.sprite = icon;
                bronzeChestItemRenderer.enabled = icon != null;
            }

            if (itemNameText != null)
            {
                itemNameText.text = names.ToString();
                manager?.ApplyFontAndMaterial(itemNameText);
            }
            if (itemCountText != null)
            {
                itemCountText.text = counts.ToString();
                manager?.ApplyFontAndMaterial(itemCountText);
            }
            if (claimButton != null)
            {
                var claimText = claimButton.GetComponentInChildren<TMP_Text>();
                if (claimText != null)
                {
                    manager?.ApplyFontAndMaterial(claimText);
                }
            }
        }

        private void OnClaimClicked()
        {
            if (!_claimable) return;
            _claimable = false;

            if (claimButton != null) claimButton.gameObject.SetActive(false);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);

            int gems = 0;
            if (_rewards != null)
                foreach (var r in _rewards)
                    if (r.type == RewardType.Gems) gems += r.amount;
            Vector3 from = itemShowImage != null ? itemShowImage.transform.position : transform.position;
            if (gems > 0) CoinFlyFx.Play(from, gems);

            StopItemShowBobOnClaim();

            if (_anim == null || !_anim.isActiveAndEnabled)
            {
                if (itemShow != null) itemShow.SetActive(false);
                base.Close();
                return;
            }
            _routine = StartCoroutine(ClaimRoutine());
        }

        private void StopItemShowBobOnClaim()
        {
            if (_itemShowBobSequence != null)
            {
                _itemShowBobSequence.Kill();
                _itemShowBobSequence = null;
            }
            if (itemShow != null)
            {
                var rt = itemShow.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.DOKill();
                    // Lướt mượt mà về vị trí gốc để bàn giao khớp với animation 3D thu vào rương, không giật cục và không thu nhỏ
                    rt.DOAnchorPos(_itemShowBasePos, 0.15f).SetEase(Ease.OutQuad).SetUpdate(true);
                    rt.DOScale(Vector3.one, 0.15f).SetEase(Ease.OutQuad).SetUpdate(true);
                }
            }
        }

        private IEnumerator ClaimRoutine()
        {
            var itemList = FindItemList(_anim);
            _anim.SetTrigger(ClaimTrigger);

            // Wait for Pickup to play and the chest to return to Idle.
            // ItemShow (UI) stays until the 3D ItemList is shown by the Pickup animation.
            float t = 0f;
            bool left = false;
            while (t < animTimeout)
            {
                if (itemShow != null && itemShow.activeSelf && (itemList == null || itemList.activeInHierarchy))
                    itemShow.SetActive(false);

                var info = _anim.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash != OpenState) left = true;
                if (left && info.shortNameHash == IdleState) break;
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }

            if (itemShow != null) itemShow.SetActive(false);
            _routine = null;
            base.Close();
        }

        /// <summary>The 3D reward holder animated by the chest clips (path: Armature.002/ItemList).</summary>
        private static GameObject FindItemList(Animator anim)
        {
            if (anim == null) return null;
            var t = anim.transform.Find("Armature.002/ItemList");
            if (t != null) return t.gameObject;
            foreach (var child in anim.GetComponentsInChildren<Transform>(true))
                if (child.name == "ItemList") return child.gameObject;
            return null;
        }

        /// <summary>Back button: ignored while the chest is opening, acts as Claim afterwards.</summary>
        public override void Close()
        {
            if (_claimable) OnClaimClicked();
        }

        private static int ResolveChestPreviewLayer()
        {
            int layer = LayerMask.NameToLayer("ChestPreview");
            return layer >= 0 ? layer : 13;
        }

        private static void SetLayerRecursively(Transform t, int layer)
        {
            if (t == null) return;
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i), layer);
            }
        }

        private static void ResolveCameraRenderRefs()
        {
            if (_cameraRenderRoot != null) return;

            _camerasConfigured = false;
            _cameraRenderRoot = GameObject.Find("CameraRender");
            if (_cameraRenderRoot == null)
            {
                _chest1CameraGo = null;
                _chest2CameraGo = null;
                _openChestCameraGo = null;
                return;
            }

            var rootT = _cameraRenderRoot.transform;
            _chest1CameraGo = rootT.Find("Chest1")?.gameObject;
            _chest2CameraGo = rootT.Find("Chest2")?.gameObject;
            _openChestCameraGo = rootT.Find("OpenChest")?.gameObject;
        }

        internal static void SetShopChestCamerasActive(bool active)
        {
            _shopChestCamerasRequested = active;
            if (active) EnsureChestRenderCamerasReady();
            else ResolveCameraRenderRefs();

            if (_chest1CameraGo != null) _chest1CameraGo.SetActive(active);
            if (_chest2CameraGo != null) _chest2CameraGo.SetActive(active);
        }

        /// <summary>
        /// Ensures offscreen 3D chest RenderTextures and SkinnedMeshRenderers remain valid on mobile GPUs,
        /// and isolates chest preview cameras onto the dedicated ChestPreview layer with MSAA/HDR disabled.
        /// </summary>
        internal static void EnsureChestRenderCamerasReady()
        {
            ResolveCameraRenderRefs();
            if (_cameraRenderRoot == null) return;
            if (_camerasConfigured) return;
            _camerasConfigured = true;

            int chestLayer = ResolveChestPreviewLayer();
            int chestMask = 1 << chestLayer;
            SetLayerRecursively(_cameraRenderRoot.transform, chestLayer);

            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.cullingMask &= ~chestMask;
                mainCam.allowMSAA = false;
                mainCam.allowHDR = false;
                mainCam.useOcclusionCulling = false;
            }
            var worldCam = Services.Get<Gameplay.GameController>()?.WorldCamera;
            if (worldCam != null && worldCam != mainCam)
            {
                worldCam.cullingMask &= ~chestMask;
                worldCam.allowMSAA = false;
                worldCam.allowHDR = false;
                worldCam.useOcclusionCulling = false;
            }

            var meshRenderers = _cameraRenderRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < meshRenderers.Length; i++)
            {
                if (meshRenderers[i] != null)
                {
                    meshRenderers[i].updateWhenOffscreen = true;
                }
            }

            var cams = _cameraRenderRoot.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++)
            {
                var cam = cams[i];
                if (cam == null) continue;

                cam.cullingMask = chestMask;
                cam.allowMSAA = false;
                cam.allowHDR = false;
                cam.useOcclusionCulling = false;

                if (cam.targetTexture == null) continue;

                var rt = cam.targetTexture;
                bool needsRecreate = false;

                if (rt.antiAliasing > 1)
                {
                    rt.Release();
                    rt.antiAliasing = 1;
                    needsRecreate = true;
                }

                if (!rt.useMipMap && rt.autoGenerateMips)
                {
                    rt.Release();
                    rt.autoGenerateMips = false;
                    needsRecreate = true;
                }

                var depthFmt = rt.depthStencilFormat;
                if (depthFmt != UnityEngine.Experimental.Rendering.GraphicsFormat.None
                    && !SystemInfo.IsFormatSupported(depthFmt, UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Render))
                {
                    rt.Release();
                    rt.depthStencilFormat = SystemInfo.IsFormatSupported(
                            UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt,
                            UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Render)
                        ? UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt
                        : UnityEngine.Experimental.Rendering.GraphicsFormat.D16_UNorm;
                    needsRecreate = true;
                }

                if (needsRecreate || !rt.IsCreated())
                {
                    rt.Create();
                }

                if (cam.isActiveAndEnabled)
                {
                    cam.Render();
                }
            }
        }
    }
}
