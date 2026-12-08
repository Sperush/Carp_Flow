using System.Collections.Generic;
using UnityEngine;

public class ScopedRegistryConfig
{
    public class ScopedRegistry
    {
        public string name;
        public string url;
        public string[] scopes;

        public ScopedRegistry(string name, string url, string[] scopes)
        {
            this.name = name;
            this.url = url;
            this.scopes = scopes;
        }
    }

    public static List<ScopedRegistry> GetRequiredScopes()
    {
        return new List<ScopedRegistry>
        {
            new ScopedRegistry(
                "Sperush SDK",
                "https://publishing.sperushglobal.com/",
                new[] { "com.sperush" }
            ),
            new ScopedRegistry(
                "OpenUPM",
                "https://package.openupm.com",
                new[] { "com.google", "com.adjust.sdk" }
            ),
            new ScopedRegistry(
                "AppLovin MAX Unity",
                "https://unity.packages.applovin.com",
                new[] { "com.applovin.mediation" }
            )
        };
    }

    public static string[] GetPackagesToAdd()
    {
        return new[] {
        "https://gitlab.com/khanhnd7952/firebase.git?path=com.google.firebase.app/package#12.10.1",
        "https://gitlab.com/khanhnd7952/firebase.git?path=com.google.firebase.analytics/package#12.10.1",
        "https://gitlab.com/khanhnd7952/firebase.git?path=com.google.firebase.crashlytics/package#12.10.1",
        "https://gitlab.com/khanhnd7952/firebase.git?path=com.google.firebase.remote-config/package#12.10.1",
        "com.sperush.core@3.2.2"
    };
    }
}
