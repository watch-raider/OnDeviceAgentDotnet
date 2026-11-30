using System.Globalization;

namespace DriverAgent.Maui.Services;

/// <summary>The device id and app version that the driver API expects at login.</summary>
public sealed class DeviceIdentity
{
    private const string DeviceIdKey = "DeviceId";

    /// <summary>A GUID generated on first use and kept in Preferences.</summary>
    public string DeviceId
    {
        get
        {
            var id = Preferences.Default.Get(DeviceIdKey, "");
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString();
                Preferences.Default.Set(DeviceIdKey, id);
            }
            return id;
        }
    }

    public double AppVersion
    {
        get
        {
            var version = AppInfo.Current.Version;
            return double.TryParse($"{version.Major}.{version.Minor}", NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 1.0;
        }
    }
}
