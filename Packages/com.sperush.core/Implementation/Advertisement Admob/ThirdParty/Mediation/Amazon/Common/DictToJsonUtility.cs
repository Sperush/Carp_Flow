using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GoogleMobileAds.Mediation.Amazon.Common {
  public class DictToJsonUtility {
    // Converts the DSA dictionary to a JSON string.
    //
    // The values of the dictionary are assumed to be integer, list of integers, string, dictionary
    // or a list of dictionaries. This is because the IAB DSA spec contains only those possible
    // types of values.
    public static string DsaDictToJsonString(Dictionary<string, object> dictionary) {
      StringBuilder sb = new StringBuilder();
      SerializeDictionary(dictionary, sb);
      return sb.ToString();
    }

    private static void SerializeDictionary(Dictionary<string, object> dictionary,
                                            StringBuilder sb) {
      sb.Append("{");
      bool first = true;
      foreach (var pair in dictionary) {
        if (!first) {
          sb.Append(",");
        }
        sb.Append($"\"{pair.Key}\":");
        SerializeValue(pair.Value, sb);
        first = false;
      }
      sb.Append("}");
    }

    private static void SerializeIntegerList(List<int> list, StringBuilder sb) {
      sb.Append("[");
      for (int i = 0; i < list.Count; i++) {
        sb.Append(list[i]);
        if (i < list.Count - 1) {
          sb.Append(",");
        }
      }
      sb.Append("]");
    }

    private static void SerializeDictionaryList(List<Dictionary<string, object>> list,
                                                StringBuilder sb) {
      sb.Append("[");
      for (int i = 0; i < list.Count; i++) {
        SerializeDictionary(list[i], sb);
        if (i < list.Count - 1) {
          sb.Append(",");
        }
      }
      sb.Append("]");
    }

    private static void SerializeValue(object value, StringBuilder sb) {
      if (value is int intValue) {
        sb.Append(intValue);
      } else if (value is List<int> intList) {
        SerializeIntegerList(intList, sb);
      } else if (value is string stringValue) {
        sb.Append($"\"{stringValue}\"");
      } else if (value is Dictionary<string, object> nestedDictionary) {
        SerializeDictionary(nestedDictionary, sb);
      } else if (value is List<Dictionary<string, object>> dictionaryList) {
        SerializeDictionaryList(dictionaryList, sb);
      }
      // Can ignore other types
    }
  }
}
