namespace Kelvin.Core.Hardware;

public interface IFanController
{
    IReadOnlyList<string> Channels { get; }
    void Set(string channelId, double percent);
    void ReleaseAll();
}
