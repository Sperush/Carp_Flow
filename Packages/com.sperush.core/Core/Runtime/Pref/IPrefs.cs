using System;
using Newtonsoft.Json;
using UnityEngine;

namespace Sperush
{
    public class IPrefs<T>
    {
        private string _key;
        private string _defaultValue;

        private bool _initCache;
        private T _cacheValue;

        public IPrefs(string key, T defaultValue)
        {
            _key = key;
            CreateDefault(defaultValue);
            _cacheValue = defaultValue;
        }

        private void CreateDefault(T defaultValue)
        {
            _defaultValue = JsonConvert.SerializeObject(defaultValue);
        }

        public T Value
        {
            get
            {
                if (!PlayerPrefs.HasKey((_key))) return JsonConvert.DeserializeObject<T>(_defaultValue);
                if (!_initCache)
                {
                    _initCache = true;
                    _cacheValue = Deserialize(PlayerPrefs.GetString(_key));
                }

                return _cacheValue;
            }
            set
            {
                string serializedValue = Serialize(value);
                PlayerPrefs.SetString(_key, serializedValue);
                _cacheValue = value;
                _onValueChange?.Invoke(value);
            }
        }

        private string Serialize(T value)
        {
            return JsonConvert.SerializeObject(value);
        }

        private T Deserialize(string serializedValue)
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(serializedValue);
            }
            catch (System.Exception)
            {
                Debug.Log(
                    $"Failed to deserialize PlayerPrefs key '{_key}' to type '{typeof(T)}'. Using default value.");
                return JsonConvert.DeserializeObject<T>(_defaultValue);
                ;
            }
        }

        public bool HasKey()
        {
            return PlayerPrefs.HasKey(_key);
        }

        public void Delete()
        {
            PlayerPrefs.DeleteKey(_key);
        }

        public void RegisterOnValueChange(Action<T> action) => _onValueChange += action;
        public void UnregisterOnValueChange(Action<T> action) => _onValueChange -= action;

        Action<T> _onValueChange;
    }
}