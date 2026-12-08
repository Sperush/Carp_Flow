using UnityEngine;

namespace Sperush
{
    /// <summary>
    /// Phát hiện gesture để mở SdkDebugger:
    /// - Lần đầu: Giữ một ngón trong góc màn hình đủ lâu, rồi trong vài giây chạm đủ 4 ngón.
    /// - Sau khi từng mở: Chạm 4 ngón tay vào màn hình cùng một lúc
    /// </summary>
    public class SquareGestureDetector : MonoBehaviour
    {
        /// <summary>Góc trên-phải: phần nhỏ cạnh màn hình (0–1 theo min(width,height)).</summary>
        private const float CornerInsetFraction = 0.12f;
        private const float CornerHoldSeconds = 1.25f;
        private const float ArmedWindowSeconds = 4f;

        private bool _cornerArmed;
        private float _armedUntilTime;
        private float _cornerHoldStartTime = -1f;
        private int _cornerHoldFingerId = -1;

        private IPrefs<bool> _debugUnlockedPrefs;
        private const string DEBUG_UNLOCK_KEY = "Sperush.DebugUnlocked";

        private void Awake()
        {
            _debugUnlockedPrefs = new IPrefs<bool>(DEBUG_UNLOCK_KEY, false);
        }

        private void Update()
        {
#if UNITY_EDITOR
            DetectEditorInput();
#endif

            if (_debugUnlockedPrefs.Value)
            {
                DetectMultiTouchGesture();
            }
            else
            {
                UpdateCornerHoldFourFingerUnlock();
            }
        }

        private static bool IsInUnlockCorner(Vector2 screenPosition)
        {
            float inset = CornerInsetFraction * Mathf.Min(Screen.width, Screen.height);
            return screenPosition.x >= Screen.width - inset && screenPosition.y >= Screen.height - inset;
        }

        /// <summary>
        /// Một ngón giữ đúng góc trên-phải (đủ lâu, không có ngón thứ hai) → arm; trong vài giây sau nếu có ≥4 ngón thì unlock.
        /// </summary>
        private void UpdateCornerHoldFourFingerUnlock()
        {
            if (_cornerArmed)
            {
                if (Time.time > _armedUntilTime)
                {
                    _cornerArmed = false;
                    _cornerHoldStartTime = -1f;
                    _cornerHoldFingerId = -1;
                }
                else if (Input.touchCount >= 4)
                {
                    OnDebugGestureDetected();
                    _cornerArmed = false;
                    _cornerHoldStartTime = -1f;
                    _cornerHoldFingerId = -1;
                }

                return;
            }

            if (Input.touchCount == 0)
            {
                _cornerHoldStartTime = -1f;
                _cornerHoldFingerId = -1;
                return;
            }

            if (Input.touchCount > 1)
            {
                _cornerHoldStartTime = -1f;
                _cornerHoldFingerId = -1;
                return;
            }

            Touch touch = Input.GetTouch(0);
            if (!IsInUnlockCorner(touch.position))
            {
                _cornerHoldStartTime = -1f;
                _cornerHoldFingerId = -1;
                return;
            }

            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                _cornerHoldStartTime = -1f;
                _cornerHoldFingerId = -1;
                return;
            }

            if (touch.phase == TouchPhase.Began || _cornerHoldFingerId != touch.fingerId)
            {
                _cornerHoldStartTime = Time.time;
                _cornerHoldFingerId = touch.fingerId;
            }

            if (Time.time - _cornerHoldStartTime >= CornerHoldSeconds)
            {
                _cornerArmed = true;
                _armedUntilTime = Time.time + ArmedWindowSeconds;
                _cornerHoldStartTime = -1f;
                _cornerHoldFingerId = -1;
            }
        }

#if UNITY_EDITOR
        private void DetectEditorInput()
        {
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.Space))
            {
                OnDebugGestureDetected();
            }
        }
#endif

        private void DetectMultiTouchGesture()
        {
            if (Input.touchCount >= 4)
            {
                OnDebugGestureDetected();
            }
        }

        private void OnDebugGestureDetected()
        {
            if (!_debugUnlockedPrefs.Value)
            {
                _debugUnlockedPrefs.Value = true;
                Debug.Log("Debug unlock gesture detected. Opening SdkDebugger...");
            }
            else
            {
                Debug.Log("Multi-touch detected! Opening SdkDebugger...");
            }

            SdkDebugger.Show();
        }
    }
}
