namespace Codomaster
{
    /// <summary>Источник текущего расчёта UTC.</summary>
    public enum ClockOrigin
    {
        Device,
        Restored,
        Reboot,
        Network,
        Server
    }
}
