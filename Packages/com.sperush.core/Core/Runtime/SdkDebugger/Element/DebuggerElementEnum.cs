using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sperush.Element
{
    public class DebuggerElementEnum : MonoBehaviour
    {
        public Dropdown dropdown;
        public Text selectedName;
        
        private Type currentEnumType;
        private Array enumValues;

        void Start()
        {
            // PopulateList() will be called through Init() instead
        }

        public void Init(Enum enumType)
        {
            if (enumType == null) return;
            
            currentEnumType = enumType.GetType();
            enumValues = Enum.GetValues(currentEnumType);
            
            PopulateList();
            
            // Set initial selection to the provided enum value
            int initialIndex = Array.IndexOf(enumValues, enumType);
            if (initialIndex >= 0)
            {
                dropdown.value = initialIndex;
                selectedName.text = enumType.ToString();
            }
        }

        void PopulateList()
        {
            if (dropdown == null || enumValues == null) return;
            
            dropdown.ClearOptions();
            
            List<string> enumNames = new List<string>();
            foreach (Enum enumValue in enumValues)
            {
                enumNames.Add(enumValue.ToString());
            }
            
            dropdown.AddOptions(enumNames);
        }

        public void Dropdown_IndexChanged(int index)
        {
            if (enumValues != null && index >= 0 && index < enumValues.Length)
            {
                Enum selectedEnum = (Enum)enumValues.GetValue(index);
                selectedName.text = selectedEnum.ToString();
            }
        }
        
        public Enum GetSelectedEnum()
        {
            if (enumValues != null && dropdown.value >= 0 && dropdown.value < enumValues.Length)
            {
                return (Enum)enumValues.GetValue(dropdown.value);
            }
            return null;
        }
    }
}