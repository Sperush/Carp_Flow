// System
using System;
using System.Reflection;

// Test
using NUnit.Framework;

// Unity
using UnityEngine;

// GUPS - AntiCheat
using GUPS.AntiCheat.Protected;

namespace GUPS.AntiCheat.Tests
{
    [TestFixture]
    public class Protected_Primitives_Tests
    {

#if UNITY_EDITOR

        [SetUp]
        public void Setup_Global_Settings()
        {
            GUPS.AntiCheat.Settings.GlobalSettings.LoadOrCreateAsset();
        }

#endif

        #region Helper - Bits

        /// <summary>
        /// Returns the raw IEEE-754 bits of a float (platform independent, no BitConverter.SingleToInt32Bits dependency).
        /// </summary>
        private static uint FloatBits(float _Value)
        {
            return BitConverter.ToUInt32(BitConverter.GetBytes(_Value), 0);
        }

        /// <summary>
        /// Builds a float from raw IEEE-754 bits.
        /// </summary>
        private static float FloatFromBits(uint _Bits)
        {
            return BitConverter.ToSingle(BitConverter.GetBytes(_Bits), 0);
        }

        /// <summary>
        /// Returns the raw IEEE-754 bits of a double.
        /// </summary>
        private static ulong DoubleBits(double _Value)
        {
            return (ulong)BitConverter.DoubleToInt64Bits(_Value);
        }

        /// <summary>
        /// Builds a double from raw IEEE-754 bits.
        /// </summary>
        private static double DoubleFromBits(ulong _Bits)
        {
            return BitConverter.Int64BitsToDouble((long)_Bits);
        }

        /// <summary>
        /// Boundary and NaN-family bit patterns for a 32-bit float that the obfuscated storage must preserve bit-exact.
        /// </summary>
        private static readonly uint[] FloatSpecialPatterns =
        {
            0x00000000u, // +0
            0x80000000u, // -0
            0x00000001u, // smallest denormal
            0x007FFFFFu, // largest denormal
            0x00800000u, // smallest normal
            0x7F7FFFFFu, // float.MaxValue
            0xFF7FFFFFu, // float.MinValue
            0x7F800000u, // +Infinity
            0xFF800000u, // -Infinity
            0x7F800001u, // smallest +sNaN
            0x7F98F97Fu, // +sNaN (customer case)
            0x7FBFFFFFu, // largest +sNaN
            0x7FC00000u, // canonical +qNaN
            0x7FFFFFFFu, // largest +qNaN
            0xFF800001u, // smallest -sNaN
            0xFF98F97Fu, // -sNaN
            0xFFBFFFFFu, // largest -sNaN
            0xFFC00000u, // canonical -qNaN
            0xFFFFFFFFu, // largest -qNaN
        };

        /// <summary>
        /// Boundary and NaN-family bit patterns for a 64-bit double that the obfuscated storage must preserve bit-exact.
        /// </summary>
        private static readonly ulong[] DoubleSpecialPatterns =
        {
            0x0000000000000000ul, // +0
            0x8000000000000000ul, // -0
            0x0000000000000001ul, // smallest denormal
            0x000FFFFFFFFFFFFFul, // largest denormal
            0x0010000000000000ul, // smallest normal
            0x7FEFFFFFFFFFFFFFul, // double.MaxValue
            0xFFEFFFFFFFFFFFFFul, // double.MinValue
            0x7FF0000000000000ul, // +Infinity
            0xFFF0000000000000ul, // -Infinity
            0x7FF0000000000001ul, // smallest +sNaN
            0x7FF4000000000000ul, // +sNaN
            0x7FF7FFFFFFFFFFFFul, // largest +sNaN
            0x7FF8000000000000ul, // canonical +qNaN
            0x7FFFFFFFFFFFFFFFul, // largest +qNaN
            0xFFF0000000000001ul, // smallest -sNaN
            0xFFF7FFFFFFFFFFFFul, // largest -sNaN
            0xFFF8000000000000ul, // canonical -qNaN
            0xFFFFFFFFFFFFFFFFul, // largest -qNaN
        };

        #endregion

        #region Helper - Reflection

        /// <summary>
        /// Returns a copy of the struct with the given private field replaced (used to inject secrets and to tamper with the honeypot).
        /// </summary>
        private static T WithPrivateField<T>(T _Instance, string _FieldName, object _Value) where T : struct
        {
            FieldInfo field = typeof(T).GetField(_FieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(field, "Private field '" + _FieldName + "' not found on " + typeof(T).Name + ".");

            object boxed = _Instance;
            field.SetValue(boxed, _Value);
            return (T)boxed;
        }

        /// <summary>
        /// Reads a private field of the struct.
        /// </summary>
        private static TField GetPrivateField<T, TField>(T _Instance, string _FieldName) where T : struct
        {
            FieldInfo field = typeof(T).GetField(_FieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(field, "Private field '" + _FieldName + "' not found on " + typeof(T).Name + ".");

            return (TField)field.GetValue(_Instance);
        }

        #endregion

        #region Integer - Int16 / Int32 / Int64

        [TestCase(short.MinValue)]
        [TestCase((short)-1)]
        [TestCase((short)0)]
        [TestCase((short)1)]
        [TestCase((short)12345)]
        [TestCase(short.MaxValue)]
        public void Protected_Int16_RoundTrip_Test(short _Value)
        {
            ProtectedInt16 protectedValue = new ProtectedInt16(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = (short)(_Value / 2);
            Assert.AreEqual((short)(_Value / 2), protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Int16_Operators_Test()
        {
            ProtectedInt16 a = (short)10;
            ProtectedInt16 b = (short)3;

            Assert.AreEqual((short)13, (a + b).Value);
            Assert.AreEqual((short)7, (a - b).Value);
            Assert.AreEqual((short)30, (a * b).Value);
            Assert.AreEqual((short)3, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedInt16(10));
            Assert.IsTrue(a.Equals(new ProtectedInt16(10)));
            Assert.IsTrue(a.Equals((short)10));

            short raw = a;
            Assert.AreEqual((short)10, raw);
            Assert.AreEqual("10", a.ToString());
        }

        [TestCase(int.MinValue)]
        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(123456789)]
        [TestCase(int.MaxValue)]
        public void Protected_Int32_RoundTrip_Test(int _Value)
        {
            ProtectedInt32 protectedValue = new ProtectedInt32(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = _Value / 2;
            Assert.AreEqual(_Value / 2, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Int32_Operators_Test()
        {
            ProtectedInt32 a = 10;
            ProtectedInt32 b = 3;

            Assert.AreEqual(13, (a + b).Value);
            Assert.AreEqual(7, (a - b).Value);
            Assert.AreEqual(30, (a * b).Value);
            Assert.AreEqual(3, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedInt32(10));
            Assert.IsTrue(a.Equals(new ProtectedInt32(10)));
            Assert.IsTrue(a.Equals(10));

            int raw = a;
            Assert.AreEqual(10, raw);
            Assert.AreEqual("10", a.ToString());
            Assert.AreEqual(10, a.GetHashCode());
        }

        [Test]
        public void Protected_Int32_Serialize_Deserialize_Test()
        {
            ProtectedInt32 original = new ProtectedInt32(-987654321);
            original.Serialize(out int obfuscated, out int secret);

            Assert.AreNotEqual(-987654321, obfuscated, "Value must be stored obfuscated.");
            Assert.AreEqual(-987654321, obfuscated ^ secret);

            ProtectedInt32 restored = new ProtectedInt32(0);
            restored.Deserialize(obfuscated, secret);

            Assert.AreEqual(-987654321, restored.Value);
            Assert.IsTrue(restored.HasIntegrity);
        }

        [TestCase(long.MinValue)]
        [TestCase(-1L)]
        [TestCase(0L)]
        [TestCase(1L)]
        [TestCase(9876543210L)]
        [TestCase(long.MaxValue)]
        public void Protected_Int64_RoundTrip_Test(long _Value)
        {
            ProtectedInt64 protectedValue = new ProtectedInt64(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = _Value / 2;
            Assert.AreEqual(_Value / 2, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Int64_Operators_Test()
        {
            ProtectedInt64 a = 10L;
            ProtectedInt64 b = 3L;

            Assert.AreEqual(13L, (a + b).Value);
            Assert.AreEqual(7L, (a - b).Value);
            Assert.AreEqual(30L, (a * b).Value);
            Assert.AreEqual(3L, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedInt64(10L));
            Assert.IsTrue(a.Equals(10L));

            long raw = a;
            Assert.AreEqual(10L, raw);
            Assert.AreEqual("10", a.ToString());
        }

        #endregion

        #region Integer - UInt16 / UInt32 / UInt64

        [TestCase(ushort.MinValue)]
        [TestCase((ushort)1)]
        [TestCase((ushort)54321)]
        [TestCase(ushort.MaxValue)]
        public void Protected_UInt16_RoundTrip_Test(ushort _Value)
        {
            ProtectedUInt16 protectedValue = new ProtectedUInt16(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = (ushort)(_Value / 2);
            Assert.AreEqual((ushort)(_Value / 2), protectedValue.Value);
        }

        [Test]
        public void Protected_UInt16_Operators_Test()
        {
            ProtectedUInt16 a = (ushort)10;
            ProtectedUInt16 b = (ushort)3;

            Assert.AreEqual((ushort)13, (a + b).Value);
            Assert.AreEqual((ushort)7, (a - b).Value);
            Assert.AreEqual((ushort)30, (a * b).Value);
            Assert.AreEqual((ushort)3, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedUInt16(10));

            ushort raw = a;
            Assert.AreEqual((ushort)10, raw);
        }

        [TestCase(uint.MinValue)]
        [TestCase(1u)]
        [TestCase(123456789u)]
        [TestCase(uint.MaxValue)]
        public void Protected_UInt32_RoundTrip_Test(uint _Value)
        {
            ProtectedUInt32 protectedValue = new ProtectedUInt32(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = _Value / 2;
            Assert.AreEqual(_Value / 2, protectedValue.Value);
        }

        [Test]
        public void Protected_UInt32_Operators_Test()
        {
            ProtectedUInt32 a = 10u;
            ProtectedUInt32 b = 3u;

            Assert.AreEqual(13u, (a + b).Value);
            Assert.AreEqual(7u, (a - b).Value);
            Assert.AreEqual(30u, (a * b).Value);
            Assert.AreEqual(3u, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedUInt32(10u));

            uint raw = a;
            Assert.AreEqual(10u, raw);
        }

        [TestCase(ulong.MinValue)]
        [TestCase(1ul)]
        [TestCase(9876543210ul)]
        [TestCase(ulong.MaxValue)]
        public void Protected_UInt64_RoundTrip_Test(ulong _Value)
        {
            ProtectedUInt64 protectedValue = new ProtectedUInt64(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = _Value / 2;
            Assert.AreEqual(_Value / 2, protectedValue.Value);
        }

        [Test]
        public void Protected_UInt64_Operators_Test()
        {
            ProtectedUInt64 a = 10ul;
            ProtectedUInt64 b = 3ul;

            Assert.AreEqual(13ul, (a + b).Value);
            Assert.AreEqual(7ul, (a - b).Value);
            Assert.AreEqual(30ul, (a * b).Value);
            Assert.AreEqual(3ul, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedUInt64(10ul));

            ulong raw = a;
            Assert.AreEqual(10ul, raw);
        }

        #endregion

        #region Float

        [TestCase(0f)]
        [TestCase(1f)]
        [TestCase(-1f)]
        [TestCase(0.1f)]
        [TestCase(3.14159274f)]
        [TestCase(-123456.78f)]
        [TestCase(float.Epsilon)]
        [TestCase(float.MinValue)]
        [TestCase(float.MaxValue)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Protected_Float_RoundTrip_Is_BitExact_Test(float _Value)
        {
            ProtectedFloat protectedValue = new ProtectedFloat(_Value);

            Assert.AreEqual(FloatBits(_Value), FloatBits(protectedValue.Value));
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            // The setter path must be bit-exact as well.
            protectedValue = new ProtectedFloat(42f);
            protectedValue.Value = _Value;
            Assert.AreEqual(FloatBits(_Value), FloatBits(protectedValue.Value));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Float_NegativeZero_Keeps_Sign_Test()
        {
            float negativeZero = FloatFromBits(0x80000000u);

            ProtectedFloat protectedValue = new ProtectedFloat(negativeZero);

            Assert.AreEqual(0x80000000u, FloatBits(protectedValue.Value));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Float_Is_Stored_Obfuscated_Test()
        {
            const float value = 1234.5678f;

            ProtectedFloat protectedValue = new ProtectedFloat(value);
            protectedValue.Serialize(out uint obfuscated, out uint secret);

            Assert.AreNotEqual(0u, secret, "Secret must never be zero.");
            Assert.AreNotEqual(FloatBits(value), obfuscated, "Value must not be stored in plain bits.");
            Assert.AreEqual(FloatBits(value), obfuscated ^ secret, "Obfuscated bits XOR secret must yield the plain bits.");
        }

        /// <summary>
        /// Regression test for [Bug-2026-2]: a cooldown of 0.25f combined with a secret that turns the obfuscated bits into
        /// the signaling NaN 0x7F98F97F. Before the fix the bits were copied through the float view and became 0x7FD8F97F
        /// (quiet bit set), so the value read back was no longer 0.25f.
        /// </summary>
        [Test]
        public void Protected_Float_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            const float value = 0.25f;                      // 0x3E800000
            const uint expectedObfuscatedBits = 0x7F98F97Fu; // sNaN reported by the customer
            uint secret = FloatBits(value) ^ expectedObfuscatedBits; // 0x4118F97F

            ProtectedFloat protectedValue = new ProtectedFloat(0f);
            protectedValue.Deserialize(0u, secret);
            protectedValue.Value = value;

            protectedValue.Serialize(out uint obfuscated, out uint storedSecret);

            Assert.AreEqual(secret, storedSecret);
            Assert.AreEqual(expectedObfuscatedBits, obfuscated, "Obfuscated sNaN bit pattern was altered (quiet-NaN bit set?).");
            Assert.AreNotEqual(0x7FD8F97Fu, obfuscated, "Obfuscated bits were quieted to 0x7FD8F97F.");
            Assert.AreEqual(FloatBits(value), FloatBits(protectedValue.Value), "Read back value differs from written value.");
            Assert.AreEqual(value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [TestCase(0f)]
        [TestCase(0.25f)]
        [TestCase(1f)]
        [TestCase(-7.5f)]
        [TestCase(float.MaxValue)]
        [TestCase(float.Epsilon)]
        public void Protected_Float_Special_Obfuscated_Patterns_RoundTrip_Test(float _Value)
        {
            uint valueBits = FloatBits(_Value);

            foreach (uint target in FloatSpecialPatterns)
            {
                uint secret = valueBits ^ target;

                ProtectedFloat protectedValue = new ProtectedFloat(0f);
                protectedValue.Deserialize(0u, secret);
                protectedValue.Value = _Value;

                protectedValue.Serialize(out uint obfuscated, out _);

                Assert.AreEqual(target, obfuscated, "Obfuscated bits altered for pattern 0x" + target.ToString("X8") + ".");
                Assert.AreEqual(valueBits, FloatBits(protectedValue.Value), "Read back value altered for pattern 0x" + target.ToString("X8") + ".");
                Assert.IsTrue(protectedValue.HasIntegrity);
            }
        }

        /// <summary>
        /// Sweeps every sign / exponent / quiet-bit combination of the obfuscated pattern (1024 patterns), which includes
        /// every sNaN and qNaN exponent as well as infinities, denormals and zero.
        /// </summary>
        [TestCase(0.25f)]
        [TestCase(1f)]
        [TestCase(-123.456f)]
        public void Protected_Float_Every_Exponent_Pattern_RoundTrips_Test(float _Value)
        {
            uint valueBits = FloatBits(_Value);

            for (uint sign = 0; sign <= 1; sign++)
            {
                for (uint exponent = 0; exponent <= 0xFF; exponent++)
                {
                    for (uint quiet = 0; quiet <= 1; quiet++)
                    {
                        uint target = (sign << 31) | (exponent << 23) | (quiet << 22) | 0x0018F97Fu;
                        uint secret = valueBits ^ target;

                        ProtectedFloat protectedValue = new ProtectedFloat(0f);
                        protectedValue.Deserialize(0u, secret);
                        protectedValue.Value = _Value;

                        protectedValue.Serialize(out uint obfuscated, out _);

                        Assert.AreEqual(target, obfuscated, "Obfuscated bits altered for pattern 0x" + target.ToString("X8") + ".");
                        Assert.AreEqual(valueBits, FloatBits(protectedValue.Value), "Read back value altered for pattern 0x" + target.ToString("X8") + ".");
                    }
                }
            }
        }

        [TestCase(0.25f)]
        [TestCase(-0.0001f)]
        [TestCase(float.MaxValue)]
        [TestCase(float.Epsilon)]
        [TestCase(float.NegativeInfinity)]
        public void Protected_Float_Reroll_Secret_Keeps_Value_BitExact_Test(float _Value)
        {
            ProtectedFloat protectedValue = new ProtectedFloat(_Value);

            for (int i = 0; i < 256; i++)
            {
                protectedValue.Obfuscate();

                protectedValue.Serialize(out uint obfuscated, out uint secret);

                Assert.AreEqual(FloatBits(_Value), obfuscated ^ secret, "Obfuscated bits XOR secret must always yield the plain bits.");
                Assert.AreEqual(FloatBits(_Value), FloatBits(protectedValue.Value));
                Assert.IsTrue(protectedValue.HasIntegrity);
            }
        }

        [Test]
        public void Protected_Float_Serialize_Deserialize_Test()
        {
            ProtectedFloat original = new ProtectedFloat(-0.333f);
            original.Serialize(out uint obfuscated, out uint secret);

            ProtectedFloat restored = new ProtectedFloat(0f);
            restored.Deserialize(obfuscated, secret);

            Assert.AreEqual(FloatBits(-0.333f), FloatBits(restored.Value));
            Assert.IsTrue(restored.HasIntegrity);
            Assert.IsTrue(restored.CheckIntegrity());
        }

        [Test]
        public void Protected_Float_Cooldown_Decreases_To_Zero_Test()
        {
            // Mirrors the customer scenario: a cooldown that is decremented each frame and must reach zero.
            ProtectedFloat cooldown = 1.0f;
            float previous = cooldown;

            for (int frame = 0; frame < 1000 && cooldown.Value > 0f; frame++)
            {
                cooldown -= 0.0025f;
                cooldown.Obfuscate(); // reroll the secret every frame to cover many bit patterns

                Assert.Less(cooldown.Value, previous, "Cooldown must decrease monotonically.");
                previous = cooldown;
            }

            Assert.LessOrEqual(cooldown.Value, 0f, "Cooldown must reach zero.");
        }

        [Test]
        public void Protected_Float_Operators_Test()
        {
            ProtectedFloat a = 10.5f;
            ProtectedFloat b = 2.5f;

            Assert.AreEqual(13f, (a + b).Value);
            Assert.AreEqual(8f, (a - b).Value);
            Assert.AreEqual(26.25f, (a * b).Value);
            Assert.AreEqual(4.2f, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedFloat(10.5f));
            Assert.IsTrue(a.Equals(new ProtectedFloat(10.5f)));
            Assert.IsTrue(a.Equals(10.5f));

            float raw = a;
            Assert.AreEqual(10.5f, raw);
            Assert.AreEqual((10.5f).ToString(), a.ToString());
            Assert.AreEqual(a.GetHashCode(), a.GetHashCode(), "GetHashCode must be stable.");
        }

        [Test]
        public void Protected_Float_Cross_Type_Conversions_Test()
        {
            ProtectedFloat positive = 3.75f;
            ProtectedFloat negative = -3.75f;

            ProtectedInt16 asInt16 = positive;
            ProtectedInt32 asInt32 = positive;
            ProtectedInt64 asInt64 = negative;

            Assert.AreEqual((short)3, asInt16.Value);
            Assert.AreEqual(3, asInt32.Value);
            Assert.AreEqual(-3L, asInt64.Value);

            ProtectedFloat fromInt32 = new ProtectedInt32(-42);
            Assert.AreEqual(-42f, fromInt32.Value);

            ProtectedDouble asDouble = positive;
            Assert.AreEqual(3.75, asDouble.Value);

            ProtectedDecimal asDecimal = positive;
            Assert.AreEqual(3.75m, asDecimal.Value);
        }

        #endregion

        #region Double

        /// <summary>
        /// Creates a protected double whose secret is forced to the given value (ProtectedDouble has no Deserialize).
        /// </summary>
        private static ProtectedDouble CreateProtectedDoubleWithSecret(double _Value, ulong _Secret)
        {
            ProtectedDouble protectedValue = WithPrivateField(new ProtectedDouble(0), "secret", _Secret);
            protectedValue.Value = _Value;
            return protectedValue;
        }

        /// <summary>
        /// Reads the stored obfuscated bits of a protected double.
        /// </summary>
        private static ulong GetObfuscatedBits(ProtectedDouble _Value)
        {
            return GetPrivateField<ProtectedDouble, ULongDouble>(_Value, "obfuscatedValue").longValue;
        }

        [TestCase(0.0)]
        [TestCase(1.0)]
        [TestCase(-1.0)]
        [TestCase(0.1)]
        [TestCase(Math.PI)]
        [TestCase(-123456789.987654321)]
        [TestCase(double.Epsilon)]
        [TestCase(double.MinValue)]
        [TestCase(double.MaxValue)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void Protected_Double_RoundTrip_Is_BitExact_Test(double _Value)
        {
            ProtectedDouble protectedValue = new ProtectedDouble(_Value);

            Assert.AreEqual(DoubleBits(_Value), DoubleBits(protectedValue.Value));
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue = new ProtectedDouble(42.0);
            protectedValue.Value = _Value;
            Assert.AreEqual(DoubleBits(_Value), DoubleBits(protectedValue.Value));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Double_NegativeZero_Keeps_Sign_Test()
        {
            double negativeZero = DoubleFromBits(0x8000000000000000ul);

            ProtectedDouble protectedValue = new ProtectedDouble(negativeZero);

            Assert.AreEqual(0x8000000000000000ul, DoubleBits(protectedValue.Value));
        }

        [Test]
        public void Protected_Double_Is_Stored_Obfuscated_Test()
        {
            const double value = 1234.5678;

            ProtectedDouble protectedValue = new ProtectedDouble(value);

            ulong obfuscated = GetObfuscatedBits(protectedValue);
            ulong secret = GetPrivateField<ProtectedDouble, ulong>(protectedValue, "secret");

            Assert.AreNotEqual(0ul, secret, "Secret must never be zero.");
            Assert.AreNotEqual(DoubleBits(value), obfuscated, "Value must not be stored in plain bits.");
            Assert.AreEqual(DoubleBits(value), obfuscated ^ secret);
        }

        /// <summary>
        /// Regression test for [Bug-2026-2] (double variant): obfuscated bits forming a signaling NaN must not be quieted.
        /// </summary>
        [Test]
        public void Protected_Double_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            const double value = 0.25;                                 // 0x3FD0000000000000
            const ulong expectedObfuscatedBits = 0x7FF4000000000001ul; // sNaN
            ulong secret = DoubleBits(value) ^ expectedObfuscatedBits;

            ProtectedDouble protectedValue = CreateProtectedDoubleWithSecret(value, secret);

            Assert.AreEqual(expectedObfuscatedBits, GetObfuscatedBits(protectedValue), "Obfuscated sNaN bit pattern was altered (quiet-NaN bit set?).");
            Assert.AreEqual(DoubleBits(value), DoubleBits(protectedValue.Value), "Read back value differs from written value.");
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [TestCase(0.0)]
        [TestCase(0.25)]
        [TestCase(-7.5)]
        [TestCase(double.MaxValue)]
        [TestCase(double.Epsilon)]
        public void Protected_Double_Special_Obfuscated_Patterns_RoundTrip_Test(double _Value)
        {
            ulong valueBits = DoubleBits(_Value);

            foreach (ulong target in DoubleSpecialPatterns)
            {
                ulong secret = valueBits ^ target;

                ProtectedDouble protectedValue = CreateProtectedDoubleWithSecret(_Value, secret);

                Assert.AreEqual(target, GetObfuscatedBits(protectedValue), "Obfuscated bits altered for pattern 0x" + target.ToString("X16") + ".");
                Assert.AreEqual(valueBits, DoubleBits(protectedValue.Value), "Read back value altered for pattern 0x" + target.ToString("X16") + ".");
                Assert.IsTrue(protectedValue.HasIntegrity);
            }
        }

        /// <summary>
        /// Sweeps every sign / exponent / quiet-bit combination of the obfuscated pattern (8192 patterns).
        /// </summary>
        [TestCase(0.25)]
        [TestCase(-123.456)]
        public void Protected_Double_Every_Exponent_Pattern_RoundTrips_Test(double _Value)
        {
            ulong valueBits = DoubleBits(_Value);

            for (ulong sign = 0; sign <= 1; sign++)
            {
                for (ulong exponent = 0; exponent <= 0x7FF; exponent++)
                {
                    for (ulong quiet = 0; quiet <= 1; quiet++)
                    {
                        ulong target = (sign << 63) | (exponent << 52) | (quiet << 51) | 0x000318F97F000001ul;
                        ulong secret = valueBits ^ target;

                        ProtectedDouble protectedValue = CreateProtectedDoubleWithSecret(_Value, secret);

                        Assert.AreEqual(target, GetObfuscatedBits(protectedValue), "Obfuscated bits altered for pattern 0x" + target.ToString("X16") + ".");
                        Assert.AreEqual(valueBits, DoubleBits(protectedValue.Value), "Read back value altered for pattern 0x" + target.ToString("X16") + ".");
                    }
                }
            }
        }

        [TestCase(0.25)]
        [TestCase(-0.0001)]
        [TestCase(double.MaxValue)]
        [TestCase(double.Epsilon)]
        public void Protected_Double_Reroll_Secret_Keeps_Value_BitExact_Test(double _Value)
        {
            ProtectedDouble protectedValue = new ProtectedDouble(_Value);

            for (int i = 0; i < 256; i++)
            {
                protectedValue.Obfuscate();

                Assert.AreEqual(DoubleBits(_Value), DoubleBits(protectedValue.Value));
                Assert.IsTrue(protectedValue.HasIntegrity);
            }
        }

        [Test]
        public void Protected_Double_Operators_Test()
        {
            ProtectedDouble a = 10.5;
            ProtectedDouble b = 2.5;

            Assert.AreEqual(13.0, (a + b).Value);
            Assert.AreEqual(8.0, (a - b).Value);
            Assert.AreEqual(26.25, (a * b).Value);
            Assert.AreEqual(4.2, (a / b).Value);

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedDouble(10.5));
            Assert.IsTrue(a.Equals(10.5));

            double raw = a;
            Assert.AreEqual(10.5, raw);
            Assert.AreEqual((10.5).ToString(), a.ToString());
            Assert.AreEqual(a.GetHashCode(), a.GetHashCode(), "GetHashCode must be stable.");
        }

        [Test]
        public void Protected_Double_Cross_Type_Conversions_Test()
        {
            ProtectedDouble value = -3.75;

            ProtectedInt16 asInt16 = value;
            ProtectedInt32 asInt32 = value;
            ProtectedInt64 asInt64 = value;
            ProtectedFloat asFloat = value;
            ProtectedDecimal asDecimal = value;

            Assert.AreEqual((short)-3, asInt16.Value);
            Assert.AreEqual(-3, asInt32.Value);
            Assert.AreEqual(-3L, asInt64.Value);
            Assert.AreEqual(-3.75f, asFloat.Value);
            Assert.AreEqual(-3.75m, asDecimal.Value);

            ProtectedDouble fromInt64 = new ProtectedInt64(long.MaxValue);
            Assert.AreEqual((double)long.MaxValue, fromInt64.Value);
        }

        #endregion

        #region Decimal

        [Test]
        public void Protected_Decimal_RoundTrip_Test()
        {
            decimal[] values =
            {
                0m, 1m, -1m, 0.1m, 0.0000000000000000000000000001m, 1234567.89m, -98765.4321m, decimal.MinValue, decimal.MaxValue
            };

            foreach (decimal value in values)
            {
                ProtectedDecimal protectedValue = new ProtectedDecimal(value);

                Assert.AreEqual(value, protectedValue.Value, "Round trip failed for " + value + ".");
                Assert.IsTrue(protectedValue.HasIntegrity);
                Assert.IsTrue(protectedValue.CheckIntegrity());

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedDecimal(42m);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_Decimal_Keeps_Scale_Test()
        {
            // 1.10m and 1.1m are equal but have a different scale; GetBits() storage must preserve it.
            ProtectedDecimal protectedValue = new ProtectedDecimal(1.10m);

            Assert.AreEqual("1.10", protectedValue.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        [Test]
        public void Protected_Decimal_Operators_Test()
        {
            ProtectedDecimal a = 10.5m;
            ProtectedDecimal b = 2.5m;

            Assert.IsTrue(a > b);
            Assert.IsTrue(a >= b);
            Assert.IsTrue(b < a);
            Assert.IsTrue(b <= a);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedDecimal(10.5m));
            Assert.IsTrue(a.Equals(10.5m));

            decimal raw = a;
            Assert.AreEqual(10.5m, raw);
            Assert.AreEqual((10.5m).ToString(), a.ToString());
            Assert.AreEqual((10.5m).GetHashCode(), a.GetHashCode());

            ProtectedInt32 asInt32 = a;
            ProtectedFloat asFloat = a;
            ProtectedDouble asDouble = a;
            Assert.AreEqual(10, asInt32.Value);
            Assert.AreEqual(10.5f, asFloat.Value);
            Assert.AreEqual(10.5, asDouble.Value);
        }

        #endregion

        #region Bool

        [TestCase(true)]
        [TestCase(false)]
        public void Protected_Bool_RoundTrip_Test(bool _Value)
        {
            ProtectedBool protectedValue = new ProtectedBool(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue.Value = !_Value;
            Assert.AreEqual(!_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Bool_Operators_Test()
        {
            ProtectedBool a = true;
            ProtectedBool b = false;

            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedBool(true));
            Assert.IsTrue(a.Equals(true));
            Assert.IsFalse(a.Equals(b));

            bool raw = a;
            Assert.IsTrue(raw);
            Assert.AreEqual(true.ToString(), a.ToString());
            Assert.AreEqual(true.GetHashCode(), a.GetHashCode());

            Assert.IsTrue(a && !b, "Implicit bool conversion in conditions failed.");
        }

        [Test]
        public void Protected_Bool_Serialize_Deserialize_Test()
        {
            ProtectedBool original = new ProtectedBool(true);
            original.Serialize(out byte obfuscated, out int secret);

            ProtectedBool restored = new ProtectedBool(false);
            restored.Deserialize(obfuscated, secret);

            Assert.IsTrue(restored.Value);
            Assert.IsTrue(restored.HasIntegrity);
        }

        #endregion

        #region String

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("Hello World")]
        [TestCase("Ünïcödé ✓ 日本語 🌍")]
        [TestCase("\0\t\r\n")]
        public void Protected_String_RoundTrip_Test(string _Value)
        {
            ProtectedString protectedValue = new ProtectedString(_Value);

            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
            Assert.IsTrue(protectedValue.CheckIntegrity());

            protectedValue.Obfuscate();
            Assert.AreEqual(_Value, protectedValue.Value);

            protectedValue = new ProtectedString("other");
            protectedValue.Value = _Value;
            Assert.AreEqual(_Value, protectedValue.Value);
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_String_Long_Value_RoundTrip_Test()
        {
            string value = new string('x', 10000) + "€";

            ProtectedString protectedValue = new ProtectedString(value);

            Assert.AreEqual(value, protectedValue.Value);
        }

        [Test]
        public void Protected_String_Is_Stored_Obfuscated_Test()
        {
            ProtectedString protectedValue = new ProtectedString("Secret text");
            protectedValue.Serialize(out string obfuscated, out int secret);

            Assert.AreNotEqual("Secret text", obfuscated);
            Assert.AreNotEqual(0, secret);

            ProtectedString restored = new ProtectedString("");
            restored.Deserialize(obfuscated, secret);
            Assert.AreEqual("Secret text", restored.Value);
        }

        [Test]
        public void Protected_String_Operators_Test()
        {
            ProtectedString a = "Hello";
            ProtectedString b = " World";

            Assert.AreEqual("Hello World", (a + b).Value);
            Assert.IsTrue(a != b);
            Assert.IsTrue(a == new ProtectedString("Hello"));
            Assert.IsTrue(a.Equals("Hello"));
            Assert.IsTrue(new ProtectedString(null).Equals(null));

            string raw = a;
            Assert.AreEqual("Hello", raw);
            Assert.AreEqual("Hello", a.ToString());
            Assert.AreEqual("Hello".GetHashCode(), a.GetHashCode());
            Assert.AreEqual(0, new ProtectedString(null).GetHashCode());
        }

        #endregion

        #region Vector2 / Vector3 / Vector4

        // Note: the vector / quaternion honeypot checks use Unity's approximate operators (Vector: sqrMagnitude of the
        // difference, Quaternion: dot product). Infinite components (Inf - Inf = NaN) and non-unit quaternions with a
        // squared magnitude below 1 therefore never compare equal to themselves and are excluded from the value sets.

        [Test]
        public void Protected_Vector2_RoundTrip_Test()
        {
            Vector2[] values =
            {
                Vector2.zero, Vector2.one, new Vector2(-1.5f, 2.25f), new Vector2(float.MaxValue, float.MinValue),
                new Vector2(float.Epsilon, -float.Epsilon)
            };

            foreach (Vector2 value in values)
            {
                ProtectedVector2 protectedValue = new ProtectedVector2(value);

                Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
                Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector2(Vector2.one * 42f);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_Vector2_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            uint secret = FloatBits(0.25f) ^ 0x7F98F97Fu; // 0x4118F97F
            uint[] targets = { 0x7F98F97Fu, 0xFF800001u };  // x: +sNaN (customer case), y: -sNaN
            Vector2 value = new Vector2(FloatFromBits(targets[0] ^ secret), FloatFromBits(targets[1] ^ secret));

            ProtectedVector2 protectedValue = new ProtectedVector2(Vector2.zero);
            protectedValue.Deserialize(0u, 0u, secret);
            protectedValue.Value = value;

            protectedValue.Serialize(out uint x, out uint y, out _);

            Assert.AreEqual(targets[0], x);
            Assert.AreEqual(targets[1], y);
            Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
            Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Vector2_Operators_Test()
        {
            ProtectedVector2 a = new Vector2(1f, 2f);

            Assert.IsTrue(a == new ProtectedVector2(new Vector2(1f, 2f)));
            Assert.IsTrue(a != new ProtectedVector2(Vector2.zero));
            Assert.IsTrue(a.Equals(new Vector2(1f, 2f)));

            Vector2 raw = a;
            Assert.AreEqual(new Vector2(1f, 2f), raw);

            ProtectedQuaternion asQuaternion = a;
            Assert.AreEqual(new Quaternion(1f, 2f, 0f, 0f), asQuaternion.Value);

            ProtectedVector2 fromQuaternion = new ProtectedQuaternion(new Quaternion(3f, 4f, 5f, 6f));
            Assert.AreEqual(new Vector2(3f, 4f), fromQuaternion.Value);
        }

        [Test]
        public void Protected_Vector3_RoundTrip_Test()
        {
            Vector3[] values =
            {
                Vector3.zero, Vector3.one, new Vector3(-1.5f, 2.25f, -3.125f), new Vector3(float.MaxValue, float.MinValue, float.Epsilon)
            };

            foreach (Vector3 value in values)
            {
                ProtectedVector3 protectedValue = new ProtectedVector3(value);

                Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
                Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
                Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector3(Vector3.one * 42f);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_Vector3_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            uint secret = FloatBits(0.25f) ^ 0x7F98F97Fu;
            uint[] targets = { 0x7F98F97Fu, 0x7F800001u, 0xFF98F97Fu }; // +sNaN, smallest +sNaN, -sNaN
            Vector3 value = new Vector3(FloatFromBits(targets[0] ^ secret), FloatFromBits(targets[1] ^ secret), FloatFromBits(targets[2] ^ secret));

            ProtectedVector3 protectedValue = new ProtectedVector3(Vector3.zero);
            protectedValue.Deserialize(0u, 0u, 0u, secret);
            protectedValue.Value = value;

            protectedValue.Serialize(out uint x, out uint y, out uint z, out _);

            Assert.AreEqual(targets[0], x);
            Assert.AreEqual(targets[1], y);
            Assert.AreEqual(targets[2], z);
            Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
            Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
            Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Vector3_Operators_Test()
        {
            ProtectedVector3 a = new Vector3(1f, 2f, 3f);

            Assert.IsTrue(a == new ProtectedVector3(new Vector3(1f, 2f, 3f)));
            Assert.IsTrue(a != new ProtectedVector3(Vector3.zero));
            Assert.IsTrue(a.Equals(new Vector3(1f, 2f, 3f)));

            Vector3 raw = a;
            Assert.AreEqual(new Vector3(1f, 2f, 3f), raw);
        }

        [Test]
        public void Protected_Vector4_RoundTrip_Test()
        {
            Vector4[] values =
            {
                Vector4.zero, Vector4.one, new Vector4(-1.5f, 2.25f, -3.125f, 4.0625f),
                new Vector4(float.MaxValue, float.MinValue, float.Epsilon, -float.Epsilon)
            };

            foreach (Vector4 value in values)
            {
                ProtectedVector4 protectedValue = new ProtectedVector4(value);

                Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
                Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
                Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
                Assert.AreEqual(FloatBits(value.w), FloatBits(protectedValue.Value.w));
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector4(Vector4.one * 42f);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_Vector4_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            uint secret = FloatBits(0.25f) ^ 0x7F98F97Fu;
            uint[] targets = { 0x7F98F97Fu, 0x7F800001u, 0xFF98F97Fu, 0x7FBFFFFFu }; // all four in the sNaN range
            Vector4 value = new Vector4(FloatFromBits(targets[0] ^ secret), FloatFromBits(targets[1] ^ secret), FloatFromBits(targets[2] ^ secret), FloatFromBits(targets[3] ^ secret));

            ProtectedVector4 protectedValue = new ProtectedVector4(Vector4.zero);
            protectedValue.Deserialize(0u, 0u, 0u, 0u, secret);
            protectedValue.Value = value;

            protectedValue.Serialize(out uint x, out uint y, out uint z, out uint w, out _);

            Assert.AreEqual(targets[0], x);
            Assert.AreEqual(targets[1], y);
            Assert.AreEqual(targets[2], z);
            Assert.AreEqual(targets[3], w);
            Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
            Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
            Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
            Assert.AreEqual(FloatBits(value.w), FloatBits(protectedValue.Value.w));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Vector4_Operators_Test()
        {
            ProtectedVector4 a = new Vector4(1f, 2f, 3f, 4f);

            Assert.IsTrue(a == new ProtectedVector4(new Vector4(1f, 2f, 3f, 4f)));
            Assert.IsTrue(a != new ProtectedVector4(Vector4.zero));
            Assert.IsTrue(a.Equals(new Vector4(1f, 2f, 3f, 4f)));

            Vector4 raw = a;
            Assert.AreEqual(new Vector4(1f, 2f, 3f, 4f), raw);
        }

        #endregion

        #region Quaternion

        /// <summary>
        /// Reads the stored obfuscated bits of one quaternion component (ProtectedQuaternion has no Serialize).
        /// </summary>
        private static uint GetObfuscatedBits(ProtectedQuaternion _Value, string _ComponentField)
        {
            return GetPrivateField<ProtectedQuaternion, UIntFloat>(_Value, _ComponentField).intValue;
        }

        [Test]
        public void Protected_Quaternion_RoundTrip_Test()
        {
            Quaternion[] values =
            {
                Quaternion.identity, new Quaternion(-1f, 0f, 0f, 0f), new Quaternion(0.5f, -0.5f, 0.5f, -0.5f),
                Quaternion.Euler(12.5f, -90f, 180f), new Quaternion(float.MaxValue, float.MinValue, float.Epsilon, -float.Epsilon)
            };

            foreach (Quaternion value in values)
            {
                ProtectedQuaternion protectedValue = new ProtectedQuaternion(value);

                Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
                Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
                Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
                Assert.AreEqual(FloatBits(value.w), FloatBits(protectedValue.Value.w));
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedQuaternion(Quaternion.identity);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_Quaternion_SignalingNaN_Obfuscated_Bits_Stay_Untouched_Test()
        {
            // Base component 2.0f (instead of 0.25f) so the resulting quaternion has a dot product with itself above 1 and
            // passes Unity's approximate Quaternion equality used by the honeypot check.
            uint secret = FloatBits(2.0f) ^ 0x7F98F97Fu; // 0x3F98F97F
            uint[] targets = { 0x7F98F97Fu, 0x7F800001u, 0xFF98F97Fu, 0x7FC00000u }; // +sNaN, smallest +sNaN, -sNaN, qNaN
            Quaternion value = new Quaternion(FloatFromBits(targets[0] ^ secret), FloatFromBits(targets[1] ^ secret), FloatFromBits(targets[2] ^ secret), FloatFromBits(targets[3] ^ secret));

            ProtectedQuaternion protectedValue = WithPrivateField(new ProtectedQuaternion(Quaternion.identity), "secret", secret);
            protectedValue.Value = value;

            Assert.AreEqual(targets[0], GetObfuscatedBits(protectedValue, "obfuscatedValueX"));
            Assert.AreEqual(targets[1], GetObfuscatedBits(protectedValue, "obfuscatedValueY"));
            Assert.AreEqual(targets[2], GetObfuscatedBits(protectedValue, "obfuscatedValueZ"));
            Assert.AreEqual(targets[3], GetObfuscatedBits(protectedValue, "obfuscatedValueW"));
            Assert.AreEqual(FloatBits(value.x), FloatBits(protectedValue.Value.x));
            Assert.AreEqual(FloatBits(value.y), FloatBits(protectedValue.Value.y));
            Assert.AreEqual(FloatBits(value.z), FloatBits(protectedValue.Value.z));
            Assert.AreEqual(FloatBits(value.w), FloatBits(protectedValue.Value.w));
            Assert.IsTrue(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Quaternion_Operators_Test()
        {
            ProtectedQuaternion a = new Quaternion(1f, 2f, 3f, 4f);

            Assert.IsTrue(a == new ProtectedQuaternion(new Quaternion(1f, 2f, 3f, 4f)));
            Assert.IsTrue(a != new ProtectedQuaternion(new Quaternion(-1f, -2f, -3f, -4f)));
            Assert.IsTrue(a.Equals(new Quaternion(1f, 2f, 3f, 4f)));
            Assert.IsFalse(a.Equals(Quaternion.identity));

            Quaternion raw = a;
            Assert.AreEqual(new Quaternion(1f, 2f, 3f, 4f), raw);

            ProtectedVector4Int asVector4Int = a;
            Assert.AreEqual(new Vector4(1f, 2f, 3f, 4f), asVector4Int.Value);
        }

        #endregion

        #region Vector2Int / Vector3Int / Vector4Int

        [Test]
        public void Protected_Vector2Int_RoundTrip_Test()
        {
            Vector2Int[] values = { Vector2Int.zero, Vector2Int.one, new Vector2Int(-7, 13), new Vector2Int(int.MinValue, int.MaxValue) };

            foreach (Vector2Int value in values)
            {
                ProtectedVector2Int protectedValue = new ProtectedVector2Int(value);

                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector2Int(Vector2Int.one * 42);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue == new ProtectedVector2Int(value));
            }
        }

        [Test]
        public void Protected_Vector3Int_RoundTrip_Test()
        {
            Vector3Int[] values = { Vector3Int.zero, Vector3Int.one, new Vector3Int(-7, 13, -42), new Vector3Int(int.MinValue, 0, int.MaxValue) };

            foreach (Vector3Int value in values)
            {
                ProtectedVector3Int protectedValue = new ProtectedVector3Int(value);

                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector3Int(Vector3Int.one * 42);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue == new ProtectedVector3Int(value));
            }
        }

        [Test]
        public void Protected_Vector4Int_RoundTrip_Test()
        {
            // Only integral inputs: the honeypot stores the untruncated Vector4, so non-integral inputs are reported as tampered.
            Vector4[] values = { Vector4.zero, Vector4.one, new Vector4(-7f, 13f, -42f, 99f), new Vector4(-16777216f, 16777216f, 0f, -1f) };

            foreach (Vector4 value in values)
            {
                ProtectedVector4Int protectedValue = new ProtectedVector4Int(value);

                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue.HasIntegrity);

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedVector4Int(Vector4.one * 42f);
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
                Assert.IsTrue(protectedValue == new ProtectedVector4Int(value));
            }
        }

        #endregion

        #region DateTime

        [Test]
        public void Protected_DateTime_RoundTrip_Test()
        {
            DateTime[] values = { DateTime.MinValue, DateTime.MaxValue, new DateTime(2020, 1, 1), new DateTime(1999, 12, 31, 23, 59, 59, 999) };

            foreach (DateTime value in values)
            {
                ProtectedDateTime protectedValue = new ProtectedDateTime(value);

                Assert.AreEqual(value, protectedValue.Value);
                Assert.AreEqual(value.Ticks, protectedValue.Value.Ticks);
                Assert.IsTrue(protectedValue.HasIntegrity);
                Assert.IsTrue(protectedValue.CheckIntegrity());

                protectedValue.Obfuscate();
                Assert.AreEqual(value, protectedValue.Value);

                protectedValue = new ProtectedDateTime(new DateTime(2000, 6, 15));
                protectedValue.Value = value;
                Assert.AreEqual(value, protectedValue.Value);
            }
        }

        [Test]
        public void Protected_DateTime_Operators_Test()
        {
            ProtectedDateTime a = new DateTime(2020, 1, 1);

            Assert.IsTrue(a == new ProtectedDateTime(new DateTime(2020, 1, 1)));
            Assert.IsTrue(a != new ProtectedDateTime(new DateTime(2020, 1, 2)));
            Assert.IsTrue(a.Equals(new DateTime(2020, 1, 1)));

            DateTime raw = a;
            Assert.AreEqual(new DateTime(2020, 1, 1), raw);
            Assert.AreEqual(new DateTime(2020, 1, 1).ToString(), a.ToString());
            Assert.AreEqual(new DateTime(2020, 1, 1).GetHashCode(), a.GetHashCode());
        }

        #endregion

        #region Default (uninitialized) structs

        [Test]
        public void Protected_Default_Structs_Return_Default_Values_And_Have_Integrity_Test()
        {
            Assert.AreEqual((short)0, default(ProtectedInt16).Value);
            Assert.AreEqual(0, default(ProtectedInt32).Value);
            Assert.AreEqual(0L, default(ProtectedInt64).Value);
            Assert.AreEqual((ushort)0, default(ProtectedUInt16).Value);
            Assert.AreEqual(0u, default(ProtectedUInt32).Value);
            Assert.AreEqual(0ul, default(ProtectedUInt64).Value);
            Assert.AreEqual(0f, default(ProtectedFloat).Value);
            Assert.AreEqual(0.0, default(ProtectedDouble).Value);
            Assert.AreEqual(0m, default(ProtectedDecimal).Value);
            Assert.AreEqual(false, default(ProtectedBool).Value);
            Assert.IsNull(default(ProtectedString).Value);
            Assert.AreEqual(Vector2.zero, default(ProtectedVector2).Value);
            Assert.AreEqual(Vector3.zero, default(ProtectedVector3).Value);
            Assert.AreEqual(Vector4.zero, default(ProtectedVector4).Value);
            Assert.AreEqual(Vector2Int.zero, default(ProtectedVector2Int).Value);
            Assert.AreEqual(Vector3Int.zero, default(ProtectedVector3Int).Value);
            Assert.AreEqual(Vector4.zero, default(ProtectedVector4Int).Value);
            Assert.AreEqual(new Quaternion(0f, 0f, 0f, 0f), default(ProtectedQuaternion).Value);
            Assert.AreEqual(new DateTime(), default(ProtectedDateTime).Value);

            Assert.IsTrue(default(ProtectedInt32).HasIntegrity);
            Assert.IsTrue(default(ProtectedFloat).HasIntegrity);
            Assert.IsTrue(default(ProtectedDouble).HasIntegrity);
            Assert.IsTrue(default(ProtectedString).HasIntegrity);
            Assert.IsTrue(default(ProtectedVector3).HasIntegrity);
            Assert.IsTrue(default(ProtectedQuaternion).HasIntegrity);
        }

        [Test]
        public void Protected_Default_Struct_Can_Be_Assigned_Test()
        {
            ProtectedFloat protectedFloat = default;
            protectedFloat = 1.5f;
            Assert.AreEqual(1.5f, protectedFloat.Value);
            Assert.IsTrue(protectedFloat.HasIntegrity);

            ProtectedInt32 protectedInt32 = default;
            protectedInt32 = 7;
            Assert.AreEqual(7, protectedInt32.Value);
        }

        #endregion

        #region Honeypot integrity

        // Tampering with the serialized honeypot ("fakeValue") must be detected by CheckIntegrity(). The checks are run via
        // CheckIntegrity() instead of Value so that the tests stay independent of the AntiCheatMonitor singleton.

        [Test]
        public void Protected_Int32_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedInt32 protectedValue = WithPrivateField(new ProtectedInt32(100), "fakeValue", 999999);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Float_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedFloat protectedValue = WithPrivateField(new ProtectedFloat(100f), "fakeValue", 999999f);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Float_Tampered_Honeypot_Stays_Flagged_After_Reroll_Test()
        {
            ProtectedFloat protectedValue = WithPrivateField(new ProtectedFloat(100f), "fakeValue", 999999f);
            protectedValue.CheckIntegrity();

            // Obfuscate() rewrites the honeypot from the true value; the integrity flag must remain lost.
            protectedValue.Obfuscate();

            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Double_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedDouble protectedValue = WithPrivateField(new ProtectedDouble(100.0), "fakeValue", 999999.0);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Decimal_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedDecimal protectedValue = WithPrivateField(new ProtectedDecimal(100m), "fakeValue", 999999.0);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Bool_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedBool protectedValue = WithPrivateField(new ProtectedBool(true), "fakeValue", false);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_String_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedString protectedValue = WithPrivateField(new ProtectedString("original"), "fakeValue", "tampered");

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Vector3_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedVector3 protectedValue = WithPrivateField(new ProtectedVector3(Vector3.one), "fakeValue", Vector3.one * 999f);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Quaternion_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedQuaternion protectedValue = WithPrivateField(new ProtectedQuaternion(Quaternion.identity), "fakeValue", new Quaternion(1f, 0f, 0f, 0f));

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_DateTime_Tampered_Honeypot_Is_Detected_Test()
        {
            ProtectedDateTime protectedValue = WithPrivateField(new ProtectedDateTime(new DateTime(2020, 1, 1)), "fakeValue", new DateTime(2030, 1, 1).Ticks);

            Assert.IsFalse(protectedValue.CheckIntegrity());
            Assert.IsFalse(protectedValue.HasIntegrity);
        }

        [Test]
        public void Protected_Untampered_Values_Keep_Integrity_After_Many_Operations_Test()
        {
            ProtectedInt32 protectedInt32 = 0;
            ProtectedFloat protectedFloat = 0f;
            ProtectedDouble protectedDouble = 0.0;

            for (int i = 0; i < 1000; i++)
            {
                protectedInt32 += 1;
                protectedFloat += 0.1f;
                protectedDouble += 0.1;

                if (i % 10 == 0)
                {
                    protectedInt32.Obfuscate();
                    protectedFloat.Obfuscate();
                    protectedDouble.Obfuscate();
                }
            }

            Assert.AreEqual(1000, protectedInt32.Value);
            Assert.IsTrue(protectedInt32.HasIntegrity);
            Assert.IsTrue(protectedFloat.HasIntegrity);
            Assert.IsTrue(protectedDouble.HasIntegrity);
            Assert.AreEqual(100f, protectedFloat.Value, 0.01f);
            Assert.AreEqual(100.0, protectedDouble.Value, 0.0001);
        }

        #endregion
    }
}
