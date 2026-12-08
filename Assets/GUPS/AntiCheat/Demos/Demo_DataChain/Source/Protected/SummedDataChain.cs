// System
using System;

// GUPS - AntiCheat
using GUPS.AntiCheat.Protected;
using GUPS.AntiCheat.Protected.Collection.Chain;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Demo data chain of <see cref="Int32"/> values that maintains a running <see cref="Sum"/> while the chain stays integral.
    /// </summary>
    /// <remarks>
    /// Data chains are useful when the order of values matters. If an integrity violation is detected the chain is cleared, the sum is preserved via a <see cref="ProtectedInt32"/>, and the primitive cheating detector is notified.
    /// In production scenarios combine chains with protected primitives (e.g. <see cref="ProtectedInt32"/> instead of <see cref="Int32"/>).
    /// </remarks>
    /// <seealso cref="DataChain{T}"/>
    /// <seealso cref="ProtectedInt32"/>
    public class SummedDataChain : DataChain<Int32>
    {
        /// <summary>
        /// Running sum of all values currently in the chain, stored as a <see cref="ProtectedInt32"/>.
        /// </summary>
        public ProtectedInt32 Sum { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="SummedDataChain"/> class with a zero sum.
        /// </summary>
        public SummedDataChain()
        {
            this.Sum = 0;
        }

        /// <summary>
        /// Appends <paramref name="_Value"/> to the chain and updates <see cref="Sum"/>. On an integrity violation the chain is cleared and the value is added to the protected sum directly.
        /// </summary>
        /// <param name="_Value">Value to append.</param>
        public void Add(Int32 _Value)
        {
            if(this.Append(_Value))
            {
                int sum = 0;

                foreach (var var_Item in this.Chain)
                {
                    sum += var_Item;
                }

                if (sum < 0)
                {
                    sum = 0;
                }

                this.Sum = sum;
            }
            else
            {
                // Integrity violation: drop the chain and continue using only the protected sum.
                this.Chain.Clear();

                this.Sum += _Value;
            }
        }

        /// <summary>
        /// Removes <paramref name="_Value"/> from the chain by appending its negation through <see cref="Add"/>.
        /// </summary>
        /// <param name="_Value">Value to subtract.</param>
        public void Remove(Int32 _Value)
        {
            this.Add(-_Value);
        }
    }
}