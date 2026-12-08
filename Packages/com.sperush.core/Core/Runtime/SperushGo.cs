using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sperush
{
    public class SperushGo : MonoBehaviour
    {
        static SperushGo _instance;

        public static SperushGo Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("SperushGo");
                    _instance = go.AddComponent<SperushGo>();
                    DontDestroyOnLoad(go);
                }

                return _instance;
            }

            private set => _instance = value;
        }

        private readonly Queue<Action> _mainThreadActions = new Queue<Action>();
        private readonly object _queueLock = new object();

        private void Awake()
        {
            Instance = this;
        }

        public void InvokeDelay(Action action, float delay)
        {
            StartCoroutine(InvokeCoroutine(action, delay));
        }

        private IEnumerator InvokeCoroutine(Action action, float delay)
        {
            yield return new WaitForSeconds(delay);
            action?.Invoke();
        }

        public void InvokeOnMainThread(Action action)
        {
            if (action == null) return;

            lock (_queueLock)
            {
                _mainThreadActions.Enqueue(action);
            }
        }

        private void Update()
        {
            lock (_queueLock)
            {
                while (_mainThreadActions.Count > 0)
                {
                    Action action = _mainThreadActions.Dequeue();
                    try
                    {
                        action();
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                    }
                }
            }
        }
        
        public static Coroutine SStartCoroutine(IEnumerator routine)
        {
            if (Instance == null)
            {
                Debug.LogError("ZegoGo instance is not initialized. Please ensure ZegoGo is in the scene.");
                return null;
            }

            return Instance.StartCoroutine(routine);
        }
    }
}