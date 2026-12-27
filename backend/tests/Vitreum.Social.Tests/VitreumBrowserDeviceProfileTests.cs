using System.Text.Json;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class VitreumBrowserDeviceProfileTests
{
    [Fact]
    public void DefaultFallbackDerivesStableMobileChromeProfile()
    {
        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(null);

        Assert.Equal("default_fallback", result.Derivation);
        var profile = result.Profile;
        Assert.Equal("mobile_second_login", profile.Mode);
        Assert.True(profile.Mobile);
        Assert.Equal(new VitreumBrowserDeviceSize(412, 915), profile.Viewport);
        Assert.Equal(new VitreumBrowserDeviceSize(412, 915), profile.Screen);
        Assert.Equal(2.625, profile.DeviceScaleFactor);
        Assert.Equal(new VitreumBrowserDeviceOrientation("portrait-primary", 0), profile.ScreenOrientation);
        Assert.Equal(5, profile.TouchPoints);
        Assert.Equal(
            "Mozilla/5.0 (Linux; Android 14; Pixel 7a) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
            profile.UserAgent);
        Assert.Equal("Linux armv8l", profile.Platform);
        Assert.Equal("en-US,en;q=0.9", profile.AcceptLanguage);
        Assert.True(profile.UserAgentMetadata.Mobile);
        Assert.Equal("Android", profile.UserAgentMetadata.Platform);
        Assert.Equal("14.0.0", profile.UserAgentMetadata.PlatformVersion);
        Assert.Equal("arm", profile.UserAgentMetadata.Architecture);
        Assert.Equal("64", profile.UserAgentMetadata.Bitness);
        Assert.Equal("Pixel 7a", profile.UserAgentMetadata.Model);
        Assert.False(profile.UserAgentMetadata.Wow64);
        Assert.Equal(
            new[]
            {
                new VitreumBrowserDeviceBrand("Google Chrome", "131"),
                new VitreumBrowserDeviceBrand("Chromium", "131"),
                new VitreumBrowserDeviceBrand("Not_A Brand", "24"),
            },
            profile.UserAgentMetadata.Brands);
        Assert.Equal(
            new[]
            {
                new VitreumBrowserDeviceBrand("Google Chrome", "131.0.0.0"),
                new VitreumBrowserDeviceBrand("Chromium", "131.0.0.0"),
                new VitreumBrowserDeviceBrand("Not_A Brand", "24.0.0.0"),
            },
            profile.UserAgentMetadata.FullVersionList);
    }

    [Fact]
    public void EmptyDescriptorObjectUsesDefaultFallback()
    {
        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(Json("{}"));

        Assert.Equal("default_fallback", result.Derivation);
        Assert.Equal("Pixel 7a", result.Profile.UserAgentMetadata.Model);
    }

    [Fact]
    public void DesktopDescriptorUsesNearestCatalogProfile()
    {
        var raw = Json(
            """
            {
              "userAgent": "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36",
              "languages": ["fa-IR", "en-US"],
              "viewport": {"width": 412, "height": 915}
            }
            """);

        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(raw);

        Assert.Equal("catalog_nearest", result.Derivation);
        Assert.Equal("Pixel 7a", result.Profile.UserAgentMetadata.Model);
        Assert.Equal(new VitreumBrowserDeviceSize(412, 915), result.Profile.Viewport);
        Assert.Equal(new VitreumBrowserDeviceSize(412, 915), result.Profile.Screen);
        Assert.Equal("portrait-primary", result.Profile.ScreenOrientation.Type);
        Assert.Equal(2.625, result.Profile.DeviceScaleFactor);
        Assert.Equal("fa-IR,en-US;q=0.9", result.Profile.AcceptLanguage);
        Assert.Equal(5, result.Profile.TouchPoints);
    }

    [Fact]
    public void AndroidChromeDescriptorDerivesCoherentCurrentProfile()
    {
        var raw = Json(
            """
            {
              "userAgent": "Mozilla/5.0 (Linux; Android 13; SM-A536B Build/TP1A.220624.014) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.6478.122 Mobile Safari/537.36",
              "userAgentData": {
                "brands": [
                  {"brand": "Google Chrome", "version": "127"},
                  {"brand": "Chromium", "version": "127"},
                  {"brand": "Not_A Brand", "version": "24"}
                ],
                "fullVersionList": [
                  {"brand": "Google Chrome", "version": "127.0.6533.64"},
                  {"brand": "Chromium", "version": "127.0.6533.64"}
                ],
                "mobile": true,
                "platform": "Android",
                "platformVersion": "13.0.0",
                "architecture": "arm",
                "bitness": "64",
                "model": "SM-A536B"
              },
              "languages": ["en-US", "en"],
              "viewport": {"width": 360, "height": 800},
              "screen": {"width": 360, "height": 800},
              "devicePixelRatio": 3.0,
              "maxTouchPoints": 5
            }
            """);

        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(raw);

        Assert.Equal("android_current", result.Derivation);
        var profile = result.Profile;
        Assert.Equal("SM-A536B", profile.UserAgentMetadata.Model);
        Assert.Equal("13.0.0", profile.UserAgentMetadata.PlatformVersion);
        Assert.Equal(
            "Mozilla/5.0 (Linux; Android 13; SM-A536B) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/127.0.0.0 Mobile Safari/537.36",
            profile.UserAgent);
        Assert.Equal("en-US,en;q=0.9", profile.AcceptLanguage);
        Assert.Equal("Google Chrome", profile.UserAgentMetadata.FullVersionList[0].Brand);
        Assert.Equal("127.6533.64.0", profile.UserAgentMetadata.FullVersionList[0].Version);
        Assert.Equal("Google Chrome", profile.UserAgentMetadata.Brands[0].Brand);
        Assert.Equal("127", profile.UserAgentMetadata.Brands[0].Version);
    }

    [Fact]
    public void AndroidCurrentAppliesOrientationTouchAndArchitectureRules()
    {
        var raw = Json(
            """
            {
              "userAgent": "Mozilla/5.0 (Linux; Android 14; Pixel 8 Pro) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
              "userAgentData": {
                "platform": "Android",
                "mobile": true,
                "brands": [{"brand": "Google Chrome", "version": "131"}],
                "platformVersion": "13.1",
                "architecture": "x64",
                "bitness": "32"
              },
              "viewport": {"width": 915, "height": 412},
              "screen": {"width": 915, "height": 412},
              "devicePixelRatio": 2.0,
              "orientation": {"type": "landscape-secondary", "angle": 0},
              "maxTouchPoints": 0
            }
            """);

        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(raw);

        Assert.Equal("android_current", result.Derivation);
        var profile = result.Profile;
        Assert.Equal("Pixel 8 Pro", profile.UserAgentMetadata.Model);
        Assert.Equal(new VitreumBrowserDeviceSize(915, 412), profile.Viewport);
        Assert.Equal(new VitreumBrowserDeviceSize(915, 412), profile.Screen);
        Assert.Equal(new VitreumBrowserDeviceOrientation("landscape-secondary", 270), profile.ScreenOrientation);
        Assert.Equal("Linux x86_64", profile.Platform);
        Assert.Equal("x64", profile.UserAgentMetadata.Architecture);
        Assert.Equal("32", profile.UserAgentMetadata.Bitness);
        Assert.Equal(5, profile.TouchPoints);
        Assert.Contains("Android 13.1; Pixel 8 Pro", profile.UserAgent, StringComparison.Ordinal);
        Assert.Equal("13.1.0", profile.UserAgentMetadata.PlatformVersion);
        Assert.Equal(2.0, profile.DeviceScaleFactor);
    }

    [Fact]
    public void HighTouchCountIsClampedToTen()
    {
        var raw = Json(
            """
            {
              "userAgent": "Mozilla/5.0 (Linux; Android 14; Pixel 8 Pro) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
              "maxTouchPoints": 32
            }
            """);

        var result = VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(raw);

        Assert.Equal(10, result.Profile.TouchPoints);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"userAgent\":\"x\"}]")]
    [InlineData("{\"unknown\":true}")]
    [InlineData("{\"userAgent\":\"x\",\"extra\":1}")]
    [InlineData("{\"userAgent\":\"x\",\"viewport\":{\"width\":true,\"height\":500}}")]
    [InlineData("{\"userAgent\":\"x\",\"viewport\":{\"width\":159,\"height\":500}}")]
    [InlineData("{\"userAgent\":\"x\",\"viewport\":{\"width\":500}}")]
    [InlineData("{\"userAgent\":\"x\",\"devicePixelRatio\":0.4}")]
    [InlineData("{\"userAgent\":\"x\",\"orientation\":{\"type\":\"portrait-primary\",\"angle\":0,\"extra\":1}}")]
    [InlineData("{\"userAgent\":\"x\",\"orientation\":{\"type\":\"sideways\",\"angle\":0}}")]
    [InlineData("{\"userAgent\":\"x\",\"languages\":[\"not a language\"]}")]
    [InlineData("{\"userAgent\":\"x\",\"maxTouchPoints\":33}")]
    [InlineData("{\"userAgent\":\"x\",\"userAgentData\":{\"unknown\":1}}")]
    [InlineData("{\"userAgent\":\"x\",\"userAgentData\":{\"platformVersion\":\"v14\"}}")]
    [InlineData("{\"userAgent\":\"x\",\"userAgentData\":{\"brands\":[{\"brand\":\"Chrome\"}]}}")]
    public void InvalidDescriptorsFailClosed(string raw)
    {
        Assert.Throws<VitreumBrowserDeviceProfileException>(
            () => VitreumBrowserDeviceProfiles.NormalizeDeviceDescriptor(Json(raw)));
    }

    [Fact]
    public void LaunchModesAcceptOnlyKnownStrings()
    {
        Assert.Equal(
            "mobile_second_login",
            VitreumBrowserDeviceProfiles.ValidateLaunchMode(Json("\"mobile_second_login\"")));
        Assert.Equal(
            "desktop",
            VitreumBrowserDeviceProfiles.ValidateLaunchMode(Json("\"desktop\"")));
        Assert.Throws<VitreumBrowserDeviceProfileException>(
            () => VitreumBrowserDeviceProfiles.ValidateLaunchMode(null));
        Assert.Throws<VitreumBrowserDeviceProfileException>(
            () => VitreumBrowserDeviceProfiles.ValidateLaunchMode(Json("\"other\"")));
        Assert.Throws<VitreumBrowserDeviceProfileException>(
            () => VitreumBrowserDeviceProfiles.ValidateLaunchMode(Json("1")));
    }

    private static JsonElement Json(string raw)
    {
        using var document = JsonDocument.Parse(raw);
        return document.RootElement.Clone();
    }
}
