using GameStreamingHelper.Elevated.Sunshine;

namespace GameStreamingHelper.Elevated.Tests.Sunshine;

/// <summary>A Sunshine that only takes notes.</summary>
internal sealed class FakeSunshineService : ISunshineService
{
    public List<string> Calls { get; } = [];

    public bool StreamOn { get; set; }

    public bool? StopAnswer { get; set; } = true;

    public Queue<bool> StartAnswers { get; set; } = [];

    public Action? OnStop { get; set; }

    public Action? OnStart { get; set; }

    public bool IsStreamOn() => StreamOn;

    public bool? Stop()
    {
        Calls.Add("stop");
        OnStop?.Invoke();
        return StopAnswer;
    }

    public bool Start()
    {
        Calls.Add("start");
        OnStart?.Invoke();
        return !StartAnswers.TryDequeue(out bool answer) || answer;
    }
}
