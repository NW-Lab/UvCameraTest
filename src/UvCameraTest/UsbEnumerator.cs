using System.Management;
using System.Text;

namespace UvCameraTest;

/// <summary>
/// Enumerates USB devices visible to Windows via WMI (System.Management).
/// </summary>
internal static class UsbEnumerator
{
    /// <summary>
    /// Returns a formatted string listing all USB PnP devices.
    /// Falls back to a simple message if WMI is unavailable.
    /// </summary>
    public static string GetUsbDeviceList()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== USB デバイス一覧 / Connected USB devices (WMI) ===");

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Name, Status FROM Win32_PnPEntity " +
                "WHERE DeviceID LIKE 'USB%'");

            int count = 0;
            foreach (ManagementObject device in searcher.Get())
            {
                string name   = device["Name"]?.ToString()   ?? "(不明)";
                string id     = device["DeviceID"]?.ToString() ?? "";
                string status = device["Status"]?.ToString() ?? "";
                sb.AppendLine($"  [{++count}] {name}");
                sb.AppendLine($"       ID: {id}");
                sb.AppendLine($"       Status: {status}");
            }

            if (count == 0)
                sb.AppendLine("  (USB デバイスが見つかりませんでした)");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  WMI エラー: {ex.Message}");
            sb.AppendLine("  デバイスマネージャーで手動確認してください。");
        }

        return sb.ToString();
    }
}
