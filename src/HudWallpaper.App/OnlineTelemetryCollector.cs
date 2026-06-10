using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace HudWallpaper.App;

internal sealed class OnlineTelemetryCollector : IDisposable
{
    private static readonly TimeSpan LocationCacheDuration = TimeSpan.FromHours(6);

    private readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private OnlineLocation? _cachedLocation;
    private DateTimeOffset _lastLocationRead = DateTimeOffset.MinValue;
    private DateTimeOffset _lastErrorLog = DateTimeOffset.MinValue;

    public OnlineTelemetryCollector()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("YuWallpaper/1.0");
    }

    public async Task<object> CollectAsync(IReadOnlyCollection<string> requiredKinds, CancellationToken token)
    {
        try
        {
            var requested = new HashSet<string>(requiredKinds, StringComparer.OrdinalIgnoreCase);
            var needsWeather = requested.Contains("weather") || requested.Contains("sunset") || requested.Contains("solar-cycle");
            var needsMoon = requested.Contains("moon-phase");
            var needsAirQuality = requested.Contains("air-quality");
            var location = await ReadLocationCachedAsync(token);
            object? weather = null;
            object? moon = null;
            object? airQuality = null;

            if (needsWeather)
            {
                try
                {
                    weather = await ReadWeatherAsync(location, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogError(ex);
                }
            }

            if (needsMoon)
            {
                try
                {
                    moon = await ReadMoonAsync(location, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogError(ex);
                }
            }

            if (needsAirQuality)
            {
                try
                {
                    airQuality = await ReadAirQualityAsync(location, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogError(ex);
                }
            }

            var hasRequestedData = weather is not null || moon is not null || airQuality is not null;
            return new
            {
                source = "native",
                generatedAt = DateTimeOffset.UtcNow,
                online = new
                {
                    state = hasRequestedData ? "online" : "offline",
                    location = new
                    {
                        city = location.City,
                        region = location.Region,
                        country = location.Country,
                        displayName = location.DisplayName,
                        latitude = location.Latitude,
                        longitude = location.Longitude,
                        timezone = location.Timezone
                    },
                    weather,
                    moon,
                    airQuality
                }
            };
        }
        catch (Exception ex)
        {
            LogError(ex);
            return new
            {
                source = "native",
                generatedAt = DateTimeOffset.UtcNow,
                online = new
                {
                    state = "offline",
                    error = "ONLINE DATA UNAVAILABLE"
                }
            };
        }
    }

    private async Task<OnlineLocation> ReadLocationCachedAsync(CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow;
        if (_cachedLocation is not null && now - _lastLocationRead < LocationCacheDuration)
        {
            return _cachedLocation;
        }

        using var response = await _http.GetAsync("https://ipapi.co/json/", token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        var root = document.RootElement;
        if (TryGetBool(root, "error"))
        {
            throw new InvalidOperationException("IP location service returned an error.");
        }

        var latitude = GetDouble(root, "latitude");
        var longitude = GetDouble(root, "longitude");
        if (!latitude.HasValue || !longitude.HasValue)
        {
            throw new InvalidOperationException("IP location did not include coordinates.");
        }

        var city = GetString(root, "city", "UNKNOWN CITY");
        var region = GetString(root, "region", "");
        var country = GetString(root, "country_name", "");
        var timezone = GetString(root, "timezone", "auto");
        var displayName = string.Join(", ", new[] { city, region, country }.Where(part => !string.IsNullOrWhiteSpace(part)));

        _cachedLocation = new OnlineLocation(
            city,
            region,
            country,
            string.IsNullOrWhiteSpace(displayName) ? "UNKNOWN LOCATION" : displayName,
            latitude.Value,
            longitude.Value,
            timezone);
        _lastLocationRead = now;
        return _cachedLocation;
    }

    private async Task<object> ReadWeatherAsync(OnlineLocation location, CancellationToken token)
    {
        var latitude = location.Latitude.ToString(CultureInfo.InvariantCulture);
        var longitude = location.Longitude.ToString(CultureInfo.InvariantCulture);
        var url = "https://api.open-meteo.com/v1/forecast" +
            $"?latitude={Uri.EscapeDataString(latitude)}" +
            $"&longitude={Uri.EscapeDataString(longitude)}" +
            "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,is_day" +
            "&daily=sunrise,sunset,daylight_duration" +
            "&temperature_unit=celsius" +
            "&timezone=auto";

        using var response = await _http.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        var root = document.RootElement;
        var current = root.GetProperty("current");
        var daily = root.GetProperty("daily");
        var code = (int)Math.Round(GetDouble(current, "weather_code").GetValueOrDefault());
        var sunrise = GetArrayString(daily, "sunrise", 0, "");
        var sunset = GetArrayString(daily, "sunset", 0, "");
        var daylightDurationSeconds = GetArrayDouble(daily, "daylight_duration", 0);

        return new
        {
            temperatureC = GetDouble(current, "temperature_2m"),
            apparentTemperatureC = GetDouble(current, "apparent_temperature"),
            humidityPercent = GetDouble(current, "relative_humidity_2m"),
            weatherCode = code,
            condition = WeatherCodeText(code),
            isDay = GetDouble(current, "is_day").GetValueOrDefault(1) >= 0.5,
            sunrise,
            sunset,
            daylightDurationSeconds,
            timezone = GetString(root, "timezone", location.Timezone),
            timezoneAbbreviation = GetString(root, "timezone_abbreviation", ""),
            utcOffsetSeconds = GetDouble(root, "utc_offset_seconds")
        };
    }

    private async Task<object> ReadAirQualityAsync(OnlineLocation location, CancellationToken token)
    {
        var latitude = location.Latitude.ToString(CultureInfo.InvariantCulture);
        var longitude = location.Longitude.ToString(CultureInfo.InvariantCulture);
        var url = "https://air-quality-api.open-meteo.com/v1/air-quality" +
            $"?latitude={Uri.EscapeDataString(latitude)}" +
            $"&longitude={Uri.EscapeDataString(longitude)}" +
            "&current=us_aqi,pm10,pm2_5,carbon_monoxide,nitrogen_dioxide,sulphur_dioxide,ozone,uv_index" +
            "&timezone=auto";

        using var response = await _http.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        var root = document.RootElement;
        var current = root.GetProperty("current");
        var aqi = GetDouble(current, "us_aqi");

        return new
        {
            usAqi = aqi,
            status = AirQualityText(aqi),
            pm10 = GetDouble(current, "pm10"),
            pm25 = GetDouble(current, "pm2_5"),
            carbonMonoxide = GetDouble(current, "carbon_monoxide"),
            nitrogenDioxide = GetDouble(current, "nitrogen_dioxide"),
            sulphurDioxide = GetDouble(current, "sulphur_dioxide"),
            ozone = GetDouble(current, "ozone"),
            uvIndex = GetDouble(current, "uv_index"),
            time = GetString(current, "time", ""),
            timezone = GetString(root, "timezone", location.Timezone),
            timezoneAbbreviation = GetString(root, "timezone_abbreviation", "")
        };
    }

    private async Task<object> ReadMoonAsync(OnlineLocation location, CancellationToken token)
    {
        var localDate = GetLocationDate(location.Timezone);
        var latitude = location.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
        var longitude = location.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
        var date = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var url = "https://aa.usno.navy.mil/api/rstt/oneday" +
            $"?date={Uri.EscapeDataString(date)}" +
            $"&coords={Uri.EscapeDataString($"{latitude},{longitude}")}" +
            "&tz=0";

        using var response = await _http.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        var data = document.RootElement
            .GetProperty("properties")
            .GetProperty("data");
        var phase = GetString(data, "curphase", "UNKNOWN PHASE");
        var illumination = ParsePercent(GetString(data, "fracillum", ""));
        var closestPhase = "";
        if (data.TryGetProperty("closestphase", out var closest) && closest.ValueKind == JsonValueKind.Object)
        {
            closestPhase = GetString(closest, "phase", "");
        }

        return new
        {
            phase,
            phaseKey = MoonPhaseKey(phase),
            illuminationPercent = illumination,
            closestPhase
        };
    }

    private static DateOnly GetLocationDate(string timezone)
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(timezone);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        }
        catch
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timezone, out var windowsId))
            {
                try
                {
                    var zone = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                    return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
                }
                catch
                {
                }
            }

            return DateOnly.FromDateTime(DateTime.UtcNow);
        }
    }

    private void LogError(Exception ex)
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastErrorLog < TimeSpan.FromMinutes(5))
        {
            return;
        }

        _lastErrorLog = now;
        AppLog.Error("Online telemetry failed", ex);
    }

    private static string WeatherCodeText(int code)
    {
        return code switch
        {
            0 => "CLEAR SKY",
            1 => "MAINLY CLEAR",
            2 => "PARTLY CLOUDY",
            3 => "OVERCAST",
            45 or 48 => "FOG",
            51 or 53 or 55 => "DRIZZLE",
            56 or 57 => "FREEZING DRIZZLE",
            61 or 63 or 65 => "RAIN",
            66 or 67 => "FREEZING RAIN",
            71 or 73 or 75 => "SNOW",
            77 => "SNOW GRAINS",
            80 or 81 or 82 => "RAIN SHOWERS",
            85 or 86 => "SNOW SHOWERS",
            95 => "THUNDERSTORM",
            96 or 99 => "THUNDERSTORM HAIL",
            _ => "UNKNOWN WEATHER"
        };
    }

    private static string AirQualityText(double? aqi)
    {
        if (!aqi.HasValue)
        {
            return "UNKNOWN";
        }

        return aqi.Value switch
        {
            <= 50 => "GOOD",
            <= 100 => "MODERATE",
            <= 150 => "SENSITIVE",
            <= 200 => "UNHEALTHY",
            <= 300 => "VERY UNHEALTHY",
            _ => "HAZARDOUS"
        };
    }

    private static string GetArrayString(JsonElement root, string propertyName, int index, string fallback)
    {
        return root.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.Array &&
            property.GetArrayLength() > index &&
            property[index].ValueKind == JsonValueKind.String
            ? property[index].GetString() ?? fallback
            : fallback;
    }

    private static double? GetArrayDouble(JsonElement root, string propertyName, int index)
    {
        return root.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.Array &&
            property.GetArrayLength() > index
            ? GetDouble(property[index])
            : null;
    }

    private static string GetString(JsonElement root, string propertyName, string fallback)
    {
        return root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? fallback
            : fallback;
    }

    private static bool TryGetBool(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.True;
    }

    private static double? GetDouble(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return GetDouble(property);
    }

    private static double? GetDouble(JsonElement property)
    {
        if (property.ValueKind == JsonValueKind.Number && property.TryGetDouble(out var value))
        {
            return value;
        }

        if (property.ValueKind == JsonValueKind.String &&
            double.TryParse(property.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        return null;
    }

    private static double? ParsePercent(string value)
    {
        var text = value.Trim().TrimEnd('%');
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static string MoonPhaseKey(string value)
    {
        return value.Trim().ToUpperInvariant() switch
        {
            "NEW MOON" => "new",
            "WAXING CRESCENT" => "waxing-crescent",
            "FIRST QUARTER" => "first-quarter",
            "WAXING GIBBOUS" => "waxing-gibbous",
            "FULL MOON" => "full",
            "WANING GIBBOUS" => "waning-gibbous",
            "LAST QUARTER" => "last-quarter",
            "WANING CRESCENT" => "waning-crescent",
            _ => value.Trim().ToLowerInvariant().Replace(' ', '-')
        };
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    private sealed record OnlineLocation(
        string City,
        string Region,
        string Country,
        string DisplayName,
        double Latitude,
        double Longitude,
        string Timezone);
}
