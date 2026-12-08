using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    /// <summary>
    /// Provides extension methods for shuffling lists and arrays using Unity's Random system.
    /// </summary>
    public static class RandomExtension
    {
        /// <summary>
        /// Shuffles the elements of a given List<T> in-place using the Fisher-Yates algorithm.
        /// </summary>
        /// <typeparam name="T">The type of elements in the list.</typeparam>
        /// <param name="list">The list to shuffle.</param>
        public static void Shuffle<T>(this List<T> list)
        {
            int n = list.Count;
            for (int i = n - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1); // Random index from 0 to i
                (list[i], list[j]) = (list[j], list[i]); // Swap
            }
        }

        /// <summary>
        /// Shuffles the elements of a given array in-place using the Fisher-Yates algorithm.
        /// </summary>
        /// <typeparam name="T">The type of elements in the array.</typeparam>
        /// <param name="array">The array to shuffle.</param>
        public static void Shuffle<T>(this T[] array)
        {
            int n = array.Length;
            for (int i = n - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1); // Random index from 0 to i
                (array[i], array[j]) = (array[j], array[i]); // Swap
            }
        }
    }
}
