using LibreHardwareMonitor.Hardware;

namespace LumaFlow;

public interface IFanActuator
{
    string Id
    {
        get;
    }
    string Name
    {
        get;
    }
    string Hardware
    {
        get;
    }
    float? Value
    {
        get;
    }
    float Minimum
    {
        get;
    }
    float Maximum
    {
        get;
    }
    void SetSoftware(float value);
    void RestoreFirmware();
}

internal sealed class SensorFanActuator(ISensor sensor) : IFanActuator
{
    public string Id => sensor.Identifier.ToString();
    public string Name => sensor.Name;
    public string Hardware => sensor.Hardware.Name;
    public float? Value => sensor.Value;
    public float Minimum => sensor.Control!.MinSoftwareValue;
    public float Maximum => sensor.Control!.MaxSoftwareValue;
    public void SetSoftware(float value) => sensor.Control!.SetSoftware(value);
    public void RestoreFirmware() => sensor.Control!.SetDefault();
}
