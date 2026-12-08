using System;
using UnityEngine;
using Zego;

namespace _Root.Scripts
{
    public class RemoveAds : MonoBehaviour, IRemoveAdsStatus
    {
        [SerializeField] private bool removeADs;

        private void Awake()
        {
            ServiceLocator.Global.Register(typeof(IRemoveAdsStatus), this);
        }

        public bool IsRemoveAds => removeADs;
    }
}