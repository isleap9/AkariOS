using System.Security.Principal;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Live identity check: compares the elevated process identity with the interactive desktop user. When they
/// differ, HKCU-targeted operations and registry imports are redirected to the interactive user's hive.
/// </summary>
public sealed class WindowsInteractiveUserIdentity : IInteractiveUserIdentity
{
    public WindowsInteractiveUserIdentity(IUserSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        LiveSystemGuard.ThrowIfUnderTest("resolve the interactive user identity");
        if (string.IsNullOrWhiteSpace(session.Sid))
        {
            throw new ArgumentException("The interactive user SID is required.", nameof(session));
        }

        Sid = session.Sid;
        var currentSid = WindowsIdentity.GetCurrent().User?.Value;
        IsOtsElevation = currentSid is not null && !string.Equals(currentSid, session.Sid, StringComparison.OrdinalIgnoreCase);
    }

    public string Sid { get; }

    public bool IsOtsElevation { get; }
}
