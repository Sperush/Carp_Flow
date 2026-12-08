using System;
using UnityEngine;
using Zego;

namespace _Root.Scripts
{
    public class AdLoadPermission : MonoBehaviour, IAdInterstitialLoadPermission, IAdRewardedLoadPermission
    {
        [SerializeField] private bool interstitialLoadPermission = true;
        [SerializeField] private bool rewardedLoadPermission = true;

        private void Awake()
        {
            ServiceLocator.Global.Register(typeof(IAdInterstitialLoadPermission), this);
            ServiceLocator.Global.Register(typeof(IAdRewardedLoadPermission), this);
        }

        bool IAdInterstitialLoadPermission.CanLoad => interstitialLoadPermission;
        bool IAdRewardedLoadPermission.CanLoad => rewardedLoadPermission;
    }
}