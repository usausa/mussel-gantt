namespace MusselGantt.Internal;

using System.Security.Cryptography;

internal static class GanttIds
{
    public static string Create() => RandomNumberGenerator.GetHexString(16, lowercase: true);
}
