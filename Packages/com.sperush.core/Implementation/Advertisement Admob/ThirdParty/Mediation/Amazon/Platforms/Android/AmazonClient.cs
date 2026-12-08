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

#if UNITY_ANDROID

using System.Collections.Generic;
using UnityEngine;

using GoogleMobileAds.Mediation.Amazon.Common;

namespace GoogleMobileAds.Mediation.Amazon.Android {
  public class AmazonClient : IAmazonClient {
    private static AmazonClient instance = new AmazonClient();
    private const string apsInitConfigClassName = "com.amazon.aps.ads.model.ApsInitConfig";
    private const string amazonBidAdapterExtrasClassName =
        "com.google.ads.mediation.amazon.AmazonBidAdapterExtras";
    private const string amazonAdRegistrationClassName = "com.amazon.device.ads.AdRegistration";

    private AmazonClient() {}

    public static AmazonClient Instance {
      get { return instance; }
    }

    public void SetTestMode(bool testMode) {
      AndroidJavaObject apsInitConfig = new AndroidJavaObject(apsInitConfigClassName);
      apsInitConfig.Set<bool>("isTestingMode", testMode);
      AndroidJavaClass amazonBidAdapterExtrasClass =
          new AndroidJavaClass(amazonBidAdapterExtrasClassName);
      amazonBidAdapterExtrasClass.SetStatic<AndroidJavaObject>("apsInitConfig", apsInitConfig);
    }

    public void SetDsaTransparency(Dictionary<string, object> dsaDict) {
      string dsaJsonString = DictToJsonUtility.DsaDictToJsonString(dsaDict);
      AndroidJavaObject dsaJsonObject = new AndroidJavaObject("org.json.JSONObject", dsaJsonString);
      AndroidJavaClass amazonAdRegistrationClass =
          new AndroidJavaClass(amazonAdRegistrationClassName);
      amazonAdRegistrationClass.CallStatic("setDsaTransparency", dsaJsonObject);
    }
  }
}

#endif
