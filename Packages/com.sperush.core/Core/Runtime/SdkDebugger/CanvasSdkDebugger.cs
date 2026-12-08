using System;
using System.Collections.Generic;
using Sperush.Element;
using UnityEngine;

namespace Sperush
{
    class CanvasSdkDebugger : MonoBehaviour
    {
        private static CanvasSdkDebugger _instance;

        [SerializeField] private ValidatorElement elementPrefab;
        [SerializeField] private DebuggerCategoryGroup debuggerElementPrefab;
        [SerializeField] private Transform validationGrid;
        [SerializeField] private Transform categoryGrid;

        [SerializeField] private DialogStringInfo dialogStringInfo;


        private List<IValidator> _validators;
        private List<IDebuggerCategory> _categories;

        private void OnDestroy()
        {
            if (_instance.gameObject == gameObject)
            {
                _instance = null;
            }
        }

        private void OnEnable()
        {
            dialogStringInfo.gameObject.SetActive(false);
            InitializeValidators();
            InitializeCategories();
        }

        private void InitializeValidators()
        {
            ClearChildren(validationGrid);

            _validators = InterfaceInheritorFinder.CreateInstancesOfAllInheritors<IValidator>();
            foreach (var validator in _validators)
            {
                CreateValidatorElement(validator);
            }
        }

        private void InitializeCategories()
        {
            ClearChildren(categoryGrid);

            _categories = InterfaceInheritorFinder.CreateInstancesOfAllInheritors<IDebuggerCategory>();
            foreach (var category in _categories)
            {
                CreateCategoryElement(category);
            }
        }

        private void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private void CreateValidatorElement(IValidator validator)
        {
            var element = Instantiate(elementPrefab, validationGrid);
            element.Set(validator);
        }

        private void CreateCategoryElement(IDebuggerCategory category)
        {
            try
            {
                var element = Instantiate(debuggerElementPrefab, categoryGrid);
                element.Set(category);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Failed to create category element for {category?.Name}: {e.Message}");
            }
        }

        private void PrivateShowStringInfo(string title, string content)
        {
            dialogStringInfo.Show(title, content);
        }


        private static void CreateInstance()
        {
            var prefab = Resources.Load<GameObject>("CanvasSdkDebugger");
            if (prefab == null)
            {
                Debug.LogError("CanvasSdkDebugger prefab not found in Resources folder");
                return;
            }

            _instance = Instantiate(prefab).GetComponent<CanvasSdkDebugger>();
        }


        internal static void ShowVisualizer()
        {
            if (_instance == null)
            {
                CreateInstance();
            }

            _instance.gameObject.SetActive(true);
        }

        internal static void ShowStringInfo(string title, string content)
        {
            if (_instance == null)
            {
                CreateInstance();
            }

            _instance.PrivateShowStringInfo(title, content);
        }


        [ContextMenu("Test Show String Info")]
        void TestShowStringInfo()
        {
            ShowStringInfo("Test Title", "This is a test content for the string info dialog.");
        }
    }
}