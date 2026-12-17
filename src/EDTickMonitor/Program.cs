namespace EDTickMonitor;

internal class Program
{
    public static async Task Main(string[] args)
    {
        using CancellationTokenSource cts = new();
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        using TickMonitor tickMonitor = new();
        Console.WriteLine("Elite Dangerous BGS Tick Monitor");
        await tickMonitor.StartAsync(cts.Token);
    }
}
