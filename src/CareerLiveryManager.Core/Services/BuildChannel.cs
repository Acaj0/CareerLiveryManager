namespace CareerLiveryManager.Core.Services;

/// <summary>Which line of the app this is. False for a stable release; true only for beta builds.</summary>
public static class BuildChannel
{
    public static bool IsBeta => false;
}
