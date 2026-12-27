using Volo.Abp;

namespace Vitreum.Social;

public sealed record VitreumBrowserStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ProjectionPath = null,
    string? AdvancedState = null,
    string? Message = null,
    bool Active = false,
    bool HasProfile = false,
    string? DisplayName = null);

public sealed record VitreumBrowserStartRequest(
    VitreumBrowserDeviceDescriptor? DeviceDescriptor = null);

public sealed record VitreumBrowserDeviceDescriptor(
    string UserAgent,
    VitreumBrowserUserAgentData? UserAgentData = null,
    string? Platform = null,
    IReadOnlyList<string>? Languages = null,
    VitreumBrowserSize? Screen = null,
    VitreumBrowserSize? Viewport = null,
    double? DevicePixelRatio = null,
    VitreumBrowserOrientation? Orientation = null,
    bool? PointerCoarse = null,
    int? MaxTouchPoints = null);

public sealed record VitreumBrowserUserAgentData(
    IReadOnlyList<VitreumBrowserBrandVersion>? Brands = null,
    IReadOnlyList<VitreumBrowserBrandVersion>? FullVersionList = null,
    bool? Mobile = null,
    string? Platform = null,
    string? PlatformVersion = null,
    string? Architecture = null,
    string? Bitness = null,
    string? Model = null);

public sealed record VitreumBrowserBrandVersion(
    string Brand,
    string Version);

public sealed record VitreumBrowserSize(
    int Width,
    int Height);

public sealed record VitreumBrowserOrientation(
    string Type,
    int Angle);

internal static class VitreumBrowserModes
{
    internal const string MobileSecondLogin = "mobile_second_login";

    internal const string Desktop = "desktop";
}

internal static class VitreumBrowserDeviceDescriptorValidator
{
    private static readonly HashSet<string> OrientationTypes =
    [
        "portrait-primary",
        "portrait-secondary",
        "landscape-primary",
        "landscape-secondary",
    ];

    private static readonly HashSet<string> Architectures =
    [
        "",
        "arm",
        "x86",
        "arm64",
        "x64",
    ];

    private static readonly HashSet<string> BitnessValues =
    [
        "",
        "32",
        "64",
    ];

    internal static void Validate(VitreumBrowserDeviceDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return;
        }

        if (!IsPrintable(descriptor.UserAgent, 512, allowEmpty: false) ||
            !IsOptionalPrintable(descriptor.Platform, 64) ||
            !AreValidLanguages(descriptor.Languages) ||
            !IsValidSize(descriptor.Screen) ||
            !IsValidSize(descriptor.Viewport) ||
            (descriptor.DevicePixelRatio is { } ratio &&
                (!double.IsFinite(ratio) || ratio < 0.5 || ratio > 8.0)) ||
            !IsValidOrientation(descriptor.Orientation) ||
            (descriptor.MaxTouchPoints is { } touchPoints &&
                (touchPoints < 0 || touchPoints > 32)) ||
            !IsValidUserAgentData(descriptor.UserAgentData))
        {
            throw new BusinessException("social.vitreum_browser_start_invalid");
        }
    }

    private static bool IsValidUserAgentData(VitreumBrowserUserAgentData? data)
    {
        if (data is null)
        {
            return true;
        }

        return IsValidBrandList(data.Brands) &&
            IsValidBrandList(data.FullVersionList) &&
            IsOptionalPrintable(data.Platform, 64) &&
            IsOptionalPrintable(data.PlatformVersion, 20) &&
            (string.IsNullOrEmpty(data.PlatformVersion) ||
                IsPlatformVersion(data.PlatformVersion)) &&
            (data.Architecture is null || Architectures.Contains(data.Architecture)) &&
            (data.Bitness is null || BitnessValues.Contains(data.Bitness)) &&
            IsOptionalPrintable(data.Model, 64);
    }

    private static bool IsValidBrandList(IReadOnlyList<VitreumBrowserBrandVersion>? brands)
    {
        if (brands is null)
        {
            return true;
        }

        if (brands.Count > 16)
        {
            return false;
        }

        foreach (var brand in brands)
        {
            if (brand is null ||
                !IsPrintable(brand.Brand, 64, allowEmpty: false) ||
                !IsPrintable(brand.Version, 32, allowEmpty: false))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreValidLanguages(IReadOnlyList<string>? languages)
    {
        if (languages is null)
        {
            return true;
        }

        if (languages.Count > 8)
        {
            return false;
        }

        foreach (var language in languages)
        {
            if (string.IsNullOrEmpty(language) ||
                language.Length > 35 ||
                !IsBcp47(language))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidSize(VitreumBrowserSize? size)
    {
        return size is null ||
            (size.Width >= 160 && size.Width <= 4096 &&
                size.Height >= 160 && size.Height <= 4096);
    }

    private static bool IsValidOrientation(VitreumBrowserOrientation? orientation)
    {
        return orientation is null ||
            (orientation.Type is not null &&
                OrientationTypes.Contains(orientation.Type) &&
                orientation.Angle >= 0 &&
                orientation.Angle <= 360);
    }

    private static bool IsPlatformVersion(string value)
    {
        var segments = value.Split('.');
        if (segments.Length is < 1 or > 4)
        {
            return false;
        }

        foreach (var segment in segments)
        {
            if (segment.Length is < 1 or > 3 ||
                segment.Any(character => character is < '0' or > '9'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBcp47(string value)
    {
        var segments = value.Split('-');
        if (segments.Length == 0 || segments[0].Length is < 2 or > 8)
        {
            return false;
        }

        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (index == 0)
            {
                if (!segment.All(IsAsciiLetter))
                {
                    return false;
                }
                continue;
            }

            if (segment.Length is < 1 or > 8 ||
                !segment.All(character => IsAsciiLetter(character) ||
                    character is >= '0' and <= '9'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAsciiLetter(char character)
    {
        return character is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
    }

    private static bool IsOptionalPrintable(string? value, int maxLength)
    {
        return value is null || IsPrintable(value, maxLength, allowEmpty: true);
    }

    private static bool IsPrintable(string? value, int maxLength, bool allowEmpty)
    {
        if (value is null || value.Length > maxLength || (!allowEmpty && value.Length == 0))
        {
            return false;
        }

        return value.All(character => character is >= ' ' and <= '~');
    }
}

internal sealed record VitreumBrowserBridgeStatus(
    string State,
    bool ViewerActive,
    bool ProfileStored,
    string? ExpectedUsername,
    string? ProjectionPath = null,
    string? VerifiedInstagramUserId = null,
    string? VerifiedUsername = null,
    string? ProfileReference = null,
    string? SourceId = null);

internal sealed record VitreumBrowserBridgeStart(
    string ProfileId,
    string? ExpectedUsername,
    string? ExpectedPlatformUserId,
    string Mode,
    VitreumBrowserDeviceDescriptor? DeviceDescriptor = null,
    string? SourceId = null);

internal sealed record VitreumBrowserBridgeDisconnect(
    string ExpectedPlatformUserId);
