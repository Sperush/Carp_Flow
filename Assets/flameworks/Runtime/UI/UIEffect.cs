using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Flameworks.Runtime.UI
{
    public class UIEffect : MonoBehaviour
    {
        [SerializeField] protected List<UIEffect> childEffects = new List<UIEffect>();

        /// <summary>
        /// Autoplay when enabled.
        /// </summary>
        [SerializeField] protected bool autoPlay = true;

        /// <summary>
        /// Affected by timescale or not
        /// </summary>
        [SerializeField] protected bool deltaTimeIndependent = false;

        [SerializeField] protected bool forceRebuildLayout = false;
        public virtual void Start()
        {

        }

        private void OnValidate()
        {
            if (forceRebuildLayout)
            {
                //Quang: Fix layout not update correctly when enable
                foreach (var layout in GetComponentsInChildren<LayoutGroup>())
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(layout.transform as RectTransform);
                }
            }
        }

        private void OnEnable()
        {
            if(autoPlay)
            {
                ShowEffect();
            }
        }

        /// <summary>
        /// Show effect. This does not enable the game object.
        /// </summary>
        public virtual void ShowEffect()
        {
            if (forceRebuildLayout)
            {
                //Quang: Fix layout not update correctly when enable
                foreach (var layout in GetComponentsInChildren<LayoutGroup>())
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(layout.transform as RectTransform);
                }
            }
        }

        public virtual void FinishShowEffect()
        {
            if (forceRebuildLayout)
            {
                //Quang: Fix layout not update correctly when enable
                foreach (var layout in GetComponentsInChildren<LayoutGroup>())
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(layout.transform as RectTransform);
                }
            }
        }

        /// <summary>
        /// Play hide effect and disable the game object.
        /// </summary>
        public virtual void HideEffect(Action endCallback, float pDelay)
        {
            foreach (var effect in childEffects)
            {
                effect.HideEffect(null, pDelay);
            }
        }

        /// <summary>
        /// Play hide effect.
        /// </summary>
        public virtual void Close(bool disable, float pDelay)
        {
            HideEffect(() =>
            {
                if (disable)
                {
                    gameObject.SetActive(false);
                }
            }, pDelay);
        }

        public virtual void Close(float pDelay)
        {
            Close(true, pDelay);
        }
        
        public void Close()
        {
            Close(true, 0);
        }
        
        public void Close(Action endCallback)
        {
            HideEffect(() =>
            {
                endCallback?.Invoke();
                gameObject.SetActive(false);
            }, 0f);
        }
    }
}