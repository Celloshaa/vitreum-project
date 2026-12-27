using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vitreum.Social;

internal sealed class VitreumBrowserDeviceProfileException : Exception
{
    internal VitreumBrowserDeviceProfileException()
        : base("device descriptor is invalid")
    {
    }

    internal VitreumBrowserDeviceProfileException(string message)
        : base(message)
    {
    }
}

internal sealed record VitreumBrowserDeviceSize(int Width, int Height);

internal sealed record VitreumBrowserDeviceOrientation(string Type, int Angle);

internal sealed record VitreumBrowserDeviceBrand(string Brand, string Version);

internal sealed record VitreumBrowserUserAgentMetadata(
    IReadOnlyList<VitreumBrowserDeviceBrand> Brands,
    IReadOnlyList<VitreumBrowserDeviceBrand> FullVersionList,
    bool Mobile,
    string Platform,
    string PlatformVersion,
    string Architecture,
    string Bitness,
    string Model,
    bool Wow64);

internal sealed record VitreumBrowserDeviceProfile(
    string Mode,
    bool Mobile,
    VitreumBrowserDeviceSize Viewport,
    VitreumBrowserDeviceSize Screen,
    double DeviceScaleFactor,
    VitreumBrowserDeviceOrientation ScreenOrientation,
    int TouchPoints,
    string UserAgent,
    string Platform,
    string AcceptLanguage,
    VitreumBrowserUserAgentMetadata UserAgentMetadata);

internal sealed record VitreumBrowserDeviceProfileResult(
    VitreumBrowserDeviceProfile Profile,
    string Derivation);

internal static class VitreumBrowserDeviceProfiles
{
    private static readonly HashSet<string> OrientationTypes =
    [
        "portrait-primary",
        "portrait-secondary",
        "landscape-primary",
        "landscape-secondary",
    ];

    private static readonly HashSet<string> Architectures = ["", "arm", "x86", "arm64", "x64"];

    private static readonly HashSet<string> BitnessValues = ["", "32", "64"];

    private static readonly HashSet<string> DescriptorKeys =
    [
        "userAgent",
        "userAgentData",
        "platform",
        "languages",
        "screen",
        "viewport",
        "devicePixelRatio",
        "orientation",
        "pointerCoarse",
        "maxTouchPoints",
    ];

    private static readonly HashSet<string> UserAgentDataKeys =
    [
        "brands",
        "fullVersionList",
        "mobile",
        "platform",
        "platformVersion",
        "architecture",
        "bitness",
        "model",
    ];

    private static readonly HashSet<string> ChromeBrandNames = ["Google Chrome", "Chromium", "Chrome"];

    private static readonly Regex Bcp47Pattern = new(
        @"\A[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PlatformVersionPattern = new(
        @"\A[0-9]{1,3}(?:\.[0-9]{1,3}){0,3}\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ChromeVersionPattern = new(
        @"\A([0-9]{2,3})(?:\.([0-9]{1,5}))?(?:\.([0-9]{1,5}))?(?:\.([0-9]{1,5}))?\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex AndroidUserAgentVersionPattern = new(
        @"Android\s+([0-9]{1,3}(?:\.[0-9]{1,2})?)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ChromeUserAgentVersionPattern = new(
        @"\b(?:Chrome|Chromium)/([0-9]{2,3})(?:\.[0-9]+){0,3}\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ModelInUserAgentPattern = new(
        @"Android\s+[^;)]+;\s*([^;)]+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ModelBuildSuffixPattern = new(
        @"\s+Build/.*\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ForeignUserAgentPattern = new(
        @"\b(?:Edg|EdgA|OPR|Opera|SamsungBrowser|Firefox|FxiOS|CriOS|MSIE|Trident)/",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex WhitespacePattern = new(
        @"\s+",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly CatalogEntry[] Catalog =
    [
        new CatalogEntry("Pixel 7a", "14", "14.0.0", "131.0.0.0", (412, 915), 2.625),
        new CatalogEntry("SM-S911B", "14", "14.0.0", "131.0.0.0", (360, 780), 3.0),
        new CatalogEntry("Pixel 8 Pro", "15", "15.0.0", "131.0.0.0", (448, 998), 3.0),
    ];

    private const int DefaultCatalogIndex = 0;

    private static CatalogEntry DefaultCatalog => Catalog[DefaultCatalogIndex];

    internal static string ValidateLaunchMode(JsonElement? value)
    {
        if (value is { ValueKind: JsonValueKind.String } element)
        {
            var mode = element.GetString();
            if (mode is VitreumBrowserModes.MobileSecondLogin or VitreumBrowserModes.Desktop)
            {
                return mode;
            }
        }

        throw new VitreumBrowserDeviceProfileException("launch mode is invalid");
    }

    internal static VitreumBrowserDeviceProfileResult NormalizeDeviceDescriptor(JsonElement? raw)
    {
        var descriptor = ValidateDescriptor(raw);
        if (descriptor is null)
        {
            var fallback = NearestCatalog(new ValidatedDescriptor(), orientationType: null);
            var profile = BuildProfile(
                fallback.Model,
                fallback.AndroidVersion,
                fallback.PlatformVersion,
                fallback.ChromeVersion,
                fallback.Viewport,
                fallback.Screen,
                fallback.Dpr,
                fallback.Orientation,
                touchPoints: 5,
                AcceptLanguage([]),
                architecture: "arm",
                bitness: "64");
            return new VitreumBrowserDeviceProfileResult(profile, "default_fallback");
        }

        var userAgent = descriptor.UserAgent;
        var uad = descriptor.UserAgentData;
        var brandsChrome = EvaluateBrandEntries(uad.Brands, out var brandVersion);
        var fullChrome = EvaluateBrandEntries(uad.FullVersionList, out var fullBrandVersion);
        var foreignUserAgent = ForeignUserAgentPattern.IsMatch(userAgent);
        var userAgentAndroid = userAgent.Contains("Android", StringComparison.Ordinal);
        var userAgentChrome = ChromeUserAgentVersionPattern.IsMatch(userAgent);
        var uadAndroid = string.Equals(uad.Platform, "Android", StringComparison.Ordinal) &&
            uad.Mobile == true &&
            (brandsChrome || fullChrome);
        var iosUserAgent = userAgent.Contains("iPhone", StringComparison.Ordinal) ||
            userAgent.Contains("iPad", StringComparison.Ordinal) ||
            userAgent.Contains("iPod", StringComparison.Ordinal);
        var androidChrome = !foreignUserAgent &&
            !iosUserAgent &&
            ((userAgentAndroid && userAgentChrome) || uadAndroid);

        var acceptLanguage = AcceptLanguage(descriptor.Languages);
        if (!androidChrome)
        {
            string? preliminaryOrientation = descriptor.Orientation?.Type;
            var geometry = descriptor.Viewport ?? descriptor.Screen;
            if (geometry is not null)
            {
                preliminaryOrientation = geometry.Value.Width > geometry.Value.Height
                    ? "landscape-primary"
                    : "portrait-primary";
            }

            var catalog = NearestCatalog(descriptor, preliminaryOrientation);
            var profile = BuildProfile(
                catalog.Model,
                catalog.AndroidVersion,
                catalog.PlatformVersion,
                catalog.ChromeVersion,
                catalog.Viewport,
                catalog.Screen,
                catalog.Dpr,
                catalog.Orientation,
                touchPoints: 5,
                acceptLanguage,
                architecture: "arm",
                bitness: "64");
            return new VitreumBrowserDeviceProfileResult(profile, "catalog_nearest");
        }

        var userAgentVersionMatch = ChromeUserAgentVersionPattern.Match(userAgent);
        var chromeVersion = NormalizeChromeVersion(fullBrandVersion) ??
            NormalizeChromeVersion(brandVersion) ??
            NormalizeChromeVersion(
                userAgentVersionMatch.Success ? userAgentVersionMatch.Groups[1].Value + ".0.0.0" : null) ??
            DefaultCatalog.ChromeVersion;
        var (androidVersion, platformVersion) = ParseAndroidVersion(userAgent, uad);

        var modelFromUad = (uad.Model ?? string.Empty).Trim();
        var modelFromUserAgent = string.Empty;
        var modelMatch = ModelInUserAgentPattern.Match(userAgent);
        if (modelMatch.Success)
        {
            modelFromUserAgent = ModelBuildSuffixPattern
                .Replace(modelMatch.Groups[1].Value, string.Empty)
                .Trim();
        }

        var model = SafeModel(
            modelFromUad.Length > 0 ? modelFromUad : modelFromUserAgent,
            DefaultCatalog.Model);

        var viewport = descriptor.Viewport ?? descriptor.Screen;
        var screen = descriptor.Screen ?? descriptor.Viewport;
        if (viewport is null || screen is null)
        {
            var catalog = NearestCatalog(descriptor, orientationType: null);
            if (viewport is null)
            {
                viewport = catalog.Viewport;
            }

            if (screen is null)
            {
                screen = catalog.Screen;
            }
        }

        var viewportSize = viewport.GetValueOrDefault();
        var screenSize = screen.GetValueOrDefault();
        var landscape = viewportSize.Width > viewportSize.Height;
        viewportSize = SwapIfNeeded(viewportSize, landscape);
        screenSize = SwapIfNeeded(screenSize, landscape);
        var orientationType = OrientationFromDescriptor(descriptor, viewportSize);
        if (orientationType.StartsWith("landscape", StringComparison.Ordinal) != landscape)
        {
            orientationType = landscape ? "landscape-primary" : "portrait-primary";
        }

        var dpr = descriptor.DevicePixelRatio ?? DefaultCatalog.Dpr;
        var rawTouchPoints = descriptor.MaxTouchPoints;
        var touchPoints = rawTouchPoints is null or 0 ? 5 : rawTouchPoints.Value;
        touchPoints = Math.Max(1, Math.Min(10, touchPoints));
        var architecture = uad.Architecture.Length > 0 ? uad.Architecture : "arm";
        var bitness = uad.Bitness.Length > 0 ? uad.Bitness : "64";
        if (!Architectures.Contains(architecture) || architecture.Length == 0)
        {
            architecture = "arm";
        }

        if (!BitnessValues.Contains(bitness) || bitness.Length == 0)
        {
            bitness = "64";
        }

        var current = BuildProfile(
            model,
            androidVersion,
            platformVersion,
            chromeVersion,
            viewportSize,
            screenSize,
            dpr,
            orientationType,
            touchPoints,
            acceptLanguage,
            architecture,
            bitness);
        return new VitreumBrowserDeviceProfileResult(current, "android_current");
    }

    private static VitreumBrowserDeviceProfileException Fail()
    {
        return new VitreumBrowserDeviceProfileException();
    }

    private static string Printable(JsonElement? value, int maxLength, int minLength = 1)
    {
        if (value is not { ValueKind: JsonValueKind.String } element)
        {
            throw Fail();
        }

        var text = element.GetString() ?? string.Empty;
        if (text.Length < minLength || text.Length > maxLength || !IsAsciiPrintable(text))
        {
            throw Fail();
        }

        return text;
    }

    private static string OptionalPrintable(JsonElement? value, int maxLength, bool allowEmpty = true)
    {
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return string.Empty;
        }

        if (value.Value.ValueKind != JsonValueKind.String)
        {
            throw Fail();
        }

        var text = value.Value.GetString() ?? string.Empty;
        if (text.Length > maxLength)
        {
            throw Fail();
        }

        if (text.Length == 0 && allowEmpty)
        {
            return string.Empty;
        }

        if (text.Length == 0 || !IsAsciiPrintable(text))
        {
            throw Fail();
        }

        return text;
    }

    private static bool IsAsciiPrintable(string value)
    {
        foreach (var character in value)
        {
            if (character is < ' ' or > '~')
            {
                return false;
            }
        }

        return true;
    }

    private static int IntIn(JsonElement? value, int minimum, int maximum)
    {
        if (value is not { ValueKind: JsonValueKind.Number } element ||
            !element.TryGetInt32(out var number) ||
            number < minimum ||
            number > maximum)
        {
            throw Fail();
        }

        return number;
    }

    private static VitreumBrowserDeviceSize? Size(JsonElement? value)
    {
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var element = value.Value;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Fail();
        }

        var hasWidth = false;
        var hasHeight = false;
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("width"))
            {
                hasWidth = true;
            }
            else if (property.NameEquals("height"))
            {
                hasHeight = true;
            }
            else
            {
                throw Fail();
            }
        }

        if (!hasWidth || !hasHeight)
        {
            throw Fail();
        }

        return new VitreumBrowserDeviceSize(
            IntIn(element.GetProperty("width"), 160, 4096),
            IntIn(element.GetProperty("height"), 160, 4096));
    }

    private static List<VitreumBrowserDeviceBrand> BrandList(JsonElement? value)
    {
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        var element = value.Value;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > 16)
        {
            throw Fail();
        }

        var result = new List<VitreumBrowserDeviceBrand>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw Fail();
            }

            var hasBrand = false;
            var hasVersion = false;
            foreach (var property in item.EnumerateObject())
            {
                if (property.NameEquals("brand"))
                {
                    hasBrand = true;
                }
                else if (property.NameEquals("version"))
                {
                    hasVersion = true;
                }
                else
                {
                    throw Fail();
                }
            }

            if (!hasBrand || !hasVersion)
            {
                throw Fail();
            }

            result.Add(new VitreumBrowserDeviceBrand(
                Printable(item.GetProperty("brand"), 64),
                Printable(item.GetProperty("version"), 32)));
        }

        return result;
    }

    private static ValidatedUserAgentData ValidateUserAgentData(JsonElement? value)
    {
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return new ValidatedUserAgentData();
        }

        var element = value.Value;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Fail();
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!UserAgentDataKeys.Contains(property.Name))
            {
                throw Fail();
            }
        }

        var brands = BrandList(GetOptional(element, "brands"));
        var fullVersionList = BrandList(GetOptional(element, "fullVersionList"));
        bool? mobile = null;
        var mobileElement = GetOptional(element, "mobile");
        if (mobileElement is not null && mobileElement.Value.ValueKind != JsonValueKind.Null)
        {
            if (mobileElement.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw Fail();
            }

            mobile = mobileElement.Value.GetBoolean();
        }

        var platform = OptionalPrintable(GetOptional(element, "platform"), 64);
        var platformVersion = OptionalPrintable(GetOptional(element, "platformVersion"), 20);
        if (platformVersion.Length > 0 && !PlatformVersionPattern.IsMatch(platformVersion))
        {
            throw Fail();
        }

        var architecture = OptionalPrintable(GetOptional(element, "architecture"), 8);
        if (!Architectures.Contains(architecture))
        {
            throw Fail();
        }

        var bitness = OptionalPrintable(GetOptional(element, "bitness"), 8);
        if (!BitnessValues.Contains(bitness))
        {
            throw Fail();
        }

        var model = OptionalPrintable(GetOptional(element, "model"), 64);
        return new ValidatedUserAgentData
        {
            Brands = brands,
            FullVersionList = fullVersionList,
            Mobile = mobile,
            Platform = platform,
            PlatformVersion = platformVersion,
            Architecture = architecture,
            Bitness = bitness,
            Model = model,
        };
    }

    private static ValidatedDescriptor? ValidateDescriptor(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var element = raw.Value;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Fail();
        }

        var count = 0;
        foreach (var property in element.EnumerateObject())
        {
            count++;
            if (!DescriptorKeys.Contains(property.Name))
            {
                throw Fail();
            }
        }

        if (count == 0)
        {
            return null;
        }

        if (!element.TryGetProperty("userAgent", out var userAgentElement))
        {
            throw Fail();
        }

        var userAgent = Printable(userAgentElement, 512);
        var userAgentData = ValidateUserAgentData(GetOptional(element, "userAgentData"));
        var platform = OptionalPrintable(GetOptional(element, "platform"), 64);

        var languages = new List<string>();
        var languagesElement = GetOptional(element, "languages");
        if (languagesElement is not null && languagesElement.Value.ValueKind != JsonValueKind.Null)
        {
            if (languagesElement.Value.ValueKind != JsonValueKind.Array ||
                languagesElement.Value.GetArrayLength() > 8)
            {
                throw Fail();
            }

            foreach (var item in languagesElement.Value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    throw Fail();
                }

                var language = item.GetString() ?? string.Empty;
                if (language.Length > 35 || !Bcp47Pattern.IsMatch(language))
                {
                    throw Fail();
                }

                languages.Add(language);
            }
        }

        var screen = Size(GetOptional(element, "screen"));
        var viewport = Size(GetOptional(element, "viewport"));

        double? dpr = null;
        var dprElement = GetOptional(element, "devicePixelRatio");
        if (dprElement is not null && dprElement.Value.ValueKind != JsonValueKind.Null)
        {
            if (dprElement.Value.ValueKind != JsonValueKind.Number ||
                !dprElement.Value.TryGetDouble(out var parsedDpr) ||
                !double.IsFinite(parsedDpr) ||
                parsedDpr < 0.5 ||
                parsedDpr > 8.0)
            {
                throw Fail();
            }

            dpr = parsedDpr;
        }

        VitreumBrowserDeviceOrientation? orientation = null;
        var orientationElement = GetOptional(element, "orientation");
        if (orientationElement is not null && orientationElement.Value.ValueKind != JsonValueKind.Null)
        {
            var elementOrientation = orientationElement.Value;
            if (elementOrientation.ValueKind != JsonValueKind.Object)
            {
                throw Fail();
            }

            var hasType = false;
            var hasAngle = false;
            foreach (var property in elementOrientation.EnumerateObject())
            {
                if (property.NameEquals("type"))
                {
                    hasType = true;
                }
                else if (property.NameEquals("angle"))
                {
                    hasAngle = true;
                }
                else
                {
                    throw Fail();
                }
            }

            if (!hasType || !hasAngle)
            {
                throw Fail();
            }

            var typeElement = elementOrientation.GetProperty("type");
            if (typeElement.ValueKind != JsonValueKind.String)
            {
                throw Fail();
            }

            var orientationType = typeElement.GetString() ?? string.Empty;
            if (!OrientationTypes.Contains(orientationType))
            {
                throw Fail();
            }

            orientation = new VitreumBrowserDeviceOrientation(
                orientationType,
                IntIn(elementOrientation.GetProperty("angle"), 0, 360));
        }

        bool? pointerCoarse = null;
        var pointerCoarseElement = GetOptional(element, "pointerCoarse");
        if (pointerCoarseElement is not null && pointerCoarseElement.Value.ValueKind != JsonValueKind.Null)
        {
            if (pointerCoarseElement.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw Fail();
            }

            pointerCoarse = pointerCoarseElement.Value.GetBoolean();
        }

        int? touchPoints = null;
        var touchPointsElement = GetOptional(element, "maxTouchPoints");
        if (touchPointsElement is not null && touchPointsElement.Value.ValueKind != JsonValueKind.Null)
        {
            touchPoints = IntIn(touchPointsElement, 0, 32);
        }

        return new ValidatedDescriptor
        {
            UserAgent = userAgent,
            UserAgentData = userAgentData,
            Platform = platform,
            Languages = languages,
            Screen = screen is null ? null : (screen.Width, screen.Height),
            Viewport = viewport is null ? null : (viewport.Width, viewport.Height),
            DevicePixelRatio = dpr,
            Orientation = orientation,
            PointerCoarse = pointerCoarse,
            MaxTouchPoints = touchPoints,
        };
    }

    private static JsonElement? GetOptional(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) ? value : null;
    }

    private static (bool FoundChrome, string? Version) EvaluateBrandEntries(
        IReadOnlyList<VitreumBrowserDeviceBrand> entries)
    {
        var foundChrome = false;
        string? version = null;
        foreach (var entry in entries)
        {
            if (ChromeBrandNames.Contains(entry.Brand))
            {
                foundChrome = true;
                if (version is null)
                {
                    version = entry.Version;
                }
            }
        }

        return (foundChrome, version);
    }

    private static bool EvaluateBrandEntries(
        IReadOnlyList<VitreumBrowserDeviceBrand> entries,
        out string? version)
    {
        var (foundChrome, foundVersion) = EvaluateBrandEntries(entries);
        version = foundVersion;
        return foundChrome;
    }

    private static string? NormalizeChromeVersion(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var match = ChromeVersionPattern.Match(value.Trim());
        if (!match.Success)
        {
            return null;
        }

        var major = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        if (major < 80 || major > 200)
        {
            return null;
        }

        var minor = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        var build = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
        var patch = match.Groups[4].Success ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
        return FormattableString.Invariant($"{major}.{minor}.{build}.{patch}");
    }

    private static string AcceptLanguage(IReadOnlyList<string> languages)
    {
        if (languages.Count == 0)
        {
            return "en-US,en;q=0.9";
        }

        var values = new List<string> { languages[0] };
        for (var index = 1; index < languages.Count; index++)
        {
            var quality = Math.Max(0.1, 1.0 - (index * 0.1));
            values.Add($"{languages[index]};q={quality.ToString("F1", CultureInfo.InvariantCulture)}");
        }

        return string.Join(',', values);
    }

    private static string SafeModel(string value, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var character in value)
        {
            if (char.IsAsciiLetterOrDigit(character) || character is ' ' or '.' or '_' or '-')
            {
                builder.Append(character);
            }
        }

        var cleaned = WhitespacePattern.Replace(builder.ToString(), " ").Trim();
        if (cleaned.Length > 40)
        {
            cleaned = cleaned[..40];
        }

        return cleaned.Length == 0 ? fallback : cleaned;
    }

    private static (string AndroidVersion, string PlatformVersion) ParseAndroidVersion(
        string userAgent,
        ValidatedUserAgentData uad)
    {
        var platformVersion = (uad.PlatformVersion ?? string.Empty).Trim();
        var androidVersion = string.Empty;
        if (platformVersion.Length > 0)
        {
            var parts = platformVersion.Split('.');
            androidVersion = parts[0];
            if (parts.Length > 1 && parts[1] != "0")
            {
                androidVersion = $"{parts[0]}.{parts[1]}";
            }
        }

        if (androidVersion.Length == 0)
        {
            var match = AndroidUserAgentVersionPattern.Match(userAgent);
            if (match.Success)
            {
                androidVersion = match.Groups[1].Value;
            }
        }

        if (androidVersion.Length == 0)
        {
            androidVersion = "14";
        }

        if (!androidVersion.Contains('.') && platformVersion.Length == 0)
        {
            platformVersion = $"{androidVersion}.0.0";
        }
        else if (platformVersion.Length > 0 && !platformVersion.Contains('.'))
        {
            platformVersion = $"{platformVersion}.0.0";
        }
        else if (platformVersion.Length > 0 && platformVersion.Count(character => character == '.') == 1)
        {
            platformVersion = $"{platformVersion}.0";
        }

        if (!PlatformVersionPattern.IsMatch(platformVersion))
        {
            platformVersion = $"{androidVersion}.0.0";
        }

        return (androidVersion, platformVersion);
    }

    private static VitreumBrowserDeviceProfile BuildProfile(
        string model,
        string androidVersion,
        string platformVersion,
        string chromeVersion,
        (int Width, int Height) viewport,
        (int Width, int Height) screen,
        double deviceScaleFactor,
        string orientationType,
        int touchPoints,
        string acceptLanguage,
        string architecture,
        string bitness)
    {
        var chromeMatch = ChromeVersionPattern.Match(chromeVersion);
        if (!chromeMatch.Success)
        {
            throw Fail();
        }

        var major = int.Parse(chromeMatch.Groups[1].Value, CultureInfo.InvariantCulture);
        var minor = chromeMatch.Groups[2].Success ? int.Parse(chromeMatch.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        var build = chromeMatch.Groups[3].Success ? int.Parse(chromeMatch.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
        var patch = chromeMatch.Groups[4].Success ? int.Parse(chromeMatch.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
        var fullVersion = FormattableString.Invariant($"{major}.{minor}.{build}.{patch}");
        var userAgent =
            $"Mozilla/5.0 (Linux; Android {androidVersion}; {model}) " +
            "AppleWebKit/537.36 (KHTML, like Gecko) " +
            $"Chrome/{major}.0.0.0 Mobile Safari/537.36";
        var platform = architecture switch
        {
            "x64" => "Linux x86_64",
            "x86" => "Linux i686",
            _ => "Linux armv8l",
        };
        var orientationAngle = orientationType switch
        {
            "portrait-primary" => 0,
            "landscape-primary" => 90,
            "portrait-secondary" => 180,
            "landscape-secondary" => 270,
            _ => throw Fail(),
        };

        return new VitreumBrowserDeviceProfile(
            VitreumBrowserModes.MobileSecondLogin,
            Mobile: true,
            new VitreumBrowserDeviceSize(viewport.Width, viewport.Height),
            new VitreumBrowserDeviceSize(screen.Width, screen.Height),
            Math.Round(deviceScaleFactor, 3, MidpointRounding.ToEven),
            new VitreumBrowserDeviceOrientation(orientationType, orientationAngle),
            touchPoints,
            userAgent,
            platform,
            acceptLanguage,
            new VitreumBrowserUserAgentMetadata(
                [
                    new VitreumBrowserDeviceBrand("Google Chrome", major.ToString(CultureInfo.InvariantCulture)),
                    new VitreumBrowserDeviceBrand("Chromium", major.ToString(CultureInfo.InvariantCulture)),
                    new VitreumBrowserDeviceBrand("Not_A Brand", "24"),
                ],
                [
                    new VitreumBrowserDeviceBrand("Google Chrome", fullVersion),
                    new VitreumBrowserDeviceBrand("Chromium", fullVersion),
                    new VitreumBrowserDeviceBrand("Not_A Brand", "24.0.0.0"),
                ],
                Mobile: true,
                "Android",
                platformVersion,
                architecture,
                bitness,
                model,
                Wow64: false));
    }

    private static string OrientationFromDescriptor(
        ValidatedDescriptor descriptor,
        (int Width, int Height) viewport)
    {
        var landscape = viewport.Width > viewport.Height;
        var provided = descriptor.Orientation;
        if (provided is not null)
        {
            var providedLandscape = provided.Type.StartsWith("landscape", StringComparison.Ordinal);
            if (providedLandscape == landscape)
            {
                return provided.Type;
            }
        }

        return landscape ? "landscape-primary" : "portrait-primary";
    }

    private static (int Width, int Height) SwapIfNeeded((int Width, int Height) size, bool landscape)
    {
        if ((landscape && size.Width < size.Height) || (!landscape && size.Width > size.Height))
        {
            return (size.Height, size.Width);
        }

        return size;
    }

    private static CatalogSelection NearestCatalog(
        ValidatedDescriptor descriptor,
        string? orientationType)
    {
        var geometry = descriptor.Viewport ?? descriptor.Screen;
        double widthShort;
        double aspect;
        double dpr;
        bool landscape;
        if (geometry is null)
        {
            landscape = orientationType is not null &&
                orientationType.StartsWith("landscape", StringComparison.Ordinal);
            widthShort = 412;
            aspect = 412.0 / 915.0;
            dpr = 2.625;
        }
        else
        {
            widthShort = Math.Min(geometry.Value.Width, geometry.Value.Height);
            var heightLong = Math.Max(geometry.Value.Width, geometry.Value.Height);
            landscape = geometry.Value.Width > geometry.Value.Height;
            if (orientationType is not null)
            {
                landscape = orientationType.StartsWith("landscape", StringComparison.Ordinal);
            }

            aspect = widthShort / heightLong;
            dpr = descriptor.DevicePixelRatio ?? 2.625;
        }

        var best = DefaultCatalog;
        var bestScore = double.PositiveInfinity;
        foreach (var entry in Catalog)
        {
            var entryAspect = (double)entry.Viewport.Width / entry.Viewport.Height;
            var score =
                (Math.Abs(aspect - entryAspect) * 12.0) +
                (Math.Abs(widthShort - entry.Viewport.Width) / 120.0) +
                (Math.Abs(dpr - entry.Dpr) / Math.Max(dpr, 1.0) * 0.3);
            if (score < bestScore)
            {
                best = entry;
                bestScore = score;
            }
        }

        var baseViewport = (best.Viewport.Width, best.Viewport.Height);
        var viewportValue = SwapIfNeeded(baseViewport, landscape);
        var screenValue = SwapIfNeeded(baseViewport, landscape);
        var chosenOrientation = landscape ? "landscape-primary" : "portrait-primary";
        return new CatalogSelection(
            best.Model,
            best.Android,
            best.PlatformVersion,
            best.ChromeVersion,
            viewportValue,
            screenValue,
            best.Dpr,
            chosenOrientation);
    }

    private sealed record CatalogEntry(
        string Model,
        string Android,
        string PlatformVersion,
        string ChromeVersion,
        (int Width, int Height) Viewport,
        double Dpr);

    private sealed record CatalogSelection(
        string Model,
        string AndroidVersion,
        string PlatformVersion,
        string ChromeVersion,
        (int Width, int Height) Viewport,
        (int Width, int Height) Screen,
        double Dpr,
        string Orientation);

    private sealed class ValidatedDescriptor
    {
        public string UserAgent { get; init; } = string.Empty;

        public ValidatedUserAgentData UserAgentData { get; init; } = new();

        public string Platform { get; init; } = string.Empty;

        public IReadOnlyList<string> Languages { get; init; } = [];

        public (int Width, int Height)? Screen { get; init; }

        public (int Width, int Height)? Viewport { get; init; }

        public double? DevicePixelRatio { get; init; }

        public VitreumBrowserDeviceOrientation? Orientation { get; init; }

        public bool? PointerCoarse { get; init; }

        public int? MaxTouchPoints { get; init; }
    }

    private sealed class ValidatedUserAgentData
    {
        public IReadOnlyList<VitreumBrowserDeviceBrand> Brands { get; init; } = [];

        public IReadOnlyList<VitreumBrowserDeviceBrand> FullVersionList { get; init; } = [];

        public bool? Mobile { get; init; }

        public string Platform { get; init; } = string.Empty;

        public string PlatformVersion { get; init; } = string.Empty;

        public string Architecture { get; init; } = string.Empty;

        public string Bitness { get; init; } = string.Empty;

        public string Model { get; init; } = string.Empty;
    }
}
