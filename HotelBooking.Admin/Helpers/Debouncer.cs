using Microsoft.UI.Dispatching;

namespace HotelBooking_Admin.Helpers;

/// <summary>
/// Attend que l'utilisateur arrête de taper (300 ms) avant de lancer la recherche,
/// pour ne pas interroger la base à chaque touche.
/// </summary>
public sealed class Debouncer
{
    private readonly DispatcherQueueTimer _timer;
    private Action? _action;

    public Debouncer(int milliseconds = 300)
    {
        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => _action?.Invoke();
    }

    public void Run(Action action)
    {
        _action = action;
        _timer.Stop();
        _timer.Start();
    }
}
