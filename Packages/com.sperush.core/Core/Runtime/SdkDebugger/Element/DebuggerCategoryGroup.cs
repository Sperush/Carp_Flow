using System.Collections.Generic;
using Sperush.Utility;
using UnityEngine;
using UnityEngine.UI;

namespace Sperush.Element
{
    class DebuggerCategoryGroup : MonoBehaviour
    {
        [SerializeField] private Text txtCategoryName;
        [SerializeField] private Button btnPrefab;
        [SerializeField] private DebuggerElementField debuggerElementField;
        [SerializeField] private Transform grid;

        private IDebuggerCategory _category;
        private readonly List<GameObject> _dynamicElements = new List<GameObject>();

        internal void Set(IDebuggerCategory category)
        {
            _category = category;
            DrawDebugger();
        }

        private void OnEnable()
        {
            if (_category != null)
            {
                DrawDebugger();
            }
        }

        private void DrawDebugger()
        {
            if (_category == null) return;

            txtCategoryName.text = _category.Name;
            ClearDynamicElements();
            CreateFields(_category.Fields);
            CreateObjectField(_category.ObjectFields);
            CreateButtons(_category.Buttons);
        }

        private void ClearDynamicElements()
        {
            foreach (var element in _dynamicElements)
            {
                if (element != null)
                {
                    Destroy(element);
                }
            }

            _dynamicElements.Clear();
        }

        private void CreateFields(DebuggerField[] fields)
        {
            if (fields == null) return;

            foreach (var fieldData in fields)
            {
                CreateField(fieldData.Name, fieldData.Value);
            }
        }

        private void CreateObjectField(DebuggerObjectField[] objectFields)
        {
            if (objectFields == null) return;

            foreach (var objectFieldData in objectFields)
            {
                CreateField(objectFieldData.Name, ClassUtility.GetStringDebugData(objectFieldData.Value));
            }
        }

        private void CreateButtons(DebuggerButton[] buttons)
        {
            if (buttons == null) return;

            foreach (var buttonData in buttons)
            {
                CreateButton(buttonData);
            }
        }

        private void CreateButton(DebuggerButton buttonData)
        {
            var newButton = Instantiate(btnPrefab, grid);
            newButton.gameObject.SetActive(true);
            _dynamicElements.Add(newButton.gameObject);

            var buttonText = newButton.GetComponentInChildren<Text>();
            if (buttonText != null)
            {
                buttonText.text = buttonData.Name;
            }

            newButton.onClick.AddListener(() => buttonData.Action?.Invoke());
        }

        private void CreateField(string title, string value)
        {
            var newField = Instantiate(debuggerElementField, grid);
            newField.gameObject.SetActive(true);
            _dynamicElements.Add(newField.gameObject);

            newField.Set(title, value);
        }

        private void OnDestroy()
        {
            ClearDynamicElements();
        }
    }
}