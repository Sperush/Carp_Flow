using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Flameworks.Runtime.UI
{
    [RequireComponent(typeof(Button))]
    public class MultiTapBtn : MonoBehaviour
    {
        [SerializeField] private int tapCount = 10;

        public UnityEvent onMultiTap;

        private int currentTapCount = 0;
        
        private Button button;
        
        private void Awake()
        {
//#if UNITY_EDITOR || UNITY_STANDALONE
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
//#endif
        }

        private void OnClick()
        {
            currentTapCount++;
            StopAllCoroutines();
            StartCoroutine(IE_Reset());
            if (currentTapCount >= tapCount)
            {
                currentTapCount = 0;
                StopAllCoroutines();
                OnMultiTap();
            }
        }

        protected virtual void OnMultiTap()
        {
            onMultiTap.Invoke();
        }

        private IEnumerator IE_Reset()
        {
            yield return new WaitForSeconds(1f);
            currentTapCount = 0;
        }
    }
}
