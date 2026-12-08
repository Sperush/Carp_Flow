// Copyright 2025 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Collections.Generic;

using GoogleMobileAds.Mediation.Amazon.Common;

namespace GoogleMobileAds.Mediation.Amazon.Api
{
    public class Amazon
    {
        internal static readonly IAmazonClient client = AmazonClientFactory.CreateAmazonClient();

        // If testMode is true, sets test mode to true on Amazon APS SDK. If testMode is false, sets
        // test mode to false on Amazon APS SDK.
        //
        // Ensure that the test mode is set to false on the release version of your app.
        public static void SetTestMode(bool testMode)
        {
            client.SetTestMode(testMode);
        }

        // Specify the DSA transparency setting using a dictionary.
        //
        // Example format of the dictionary:
        // var dsaDict = new Dictionary<string, object>
        //    {
        //        { "dsarequired", 3 },
        //        { "pubrender", 0 },
        //        { "datatopub", 2 },
        //        { "transparency", new Dictionary<string, object>
        //            {
        //                { "platform1domain.com", new List<int> { 1 } },
        //                { "SSP2domain.com", new List<int> { 1, 2 } }
        //            }
        //        }
        //    };
        //
        // Please refer to the DSA section of the Amazon privacy doc for more details.
        public static void SetDsaTransparency(Dictionary<string, object> dsaDict)
        {
            client.SetDsaTransparency(dsaDict);
        }
    }
}

