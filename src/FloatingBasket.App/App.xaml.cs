using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace FloatingBasket.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = "Local\\FloatingBasket.SingleInstance";
    private const string ShowEventName = "Local\\FloatingBasket.ShowExisting";
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private CancellationTokenSource? _listenerCancellation;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceMutex = new Mutex(true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }
        _ownsMutex = true;

        base.OnStartup(e);
        DiagnosticsService.Initialize();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _listenerCancellation = new CancellationTokenSource();
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        if (e.Args.Contains("--settings", StringComparer.OrdinalIgnoreCase))
            Dispatcher.BeginInvoke(window.OpenSettingsFromExternalRequest);
        ListenForSecondInstance(window, _listenerCancellation.Token);
    }

    private void ListenForSecondInstance(MainWindow window, CancellationToken cancellationToken)
    {
        _ = Task.Run(() =>
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (_showEvent?.WaitOne(500) == true)
                    Dispatcher.Invoke(window.ShowFromExternalRequest);
            }
        }, cancellationToken);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        _listenerCancellation?.Cancel();
        _showEvent?.Set();
        _showEvent?.Dispose();
        _listenerCancellation?.Dispose();
        if (_ownsMutex) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        DiagnosticsService.Log(e.Exception, "Unhandled UI exception.");
        e.Handled = true;
        System.Windows.MessageBox.Show(
            $"Floating Basket encountered an error and will close.\n\nLog: {DiagnosticsService.LogPath}",
            "Floating Basket",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Error);
        Shutdown(-1);
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            DiagnosticsService.Log(exception, "Unhandled background exception.");
        else
            DiagnosticsService.Write($"Unhandled background error: {e.ExceptionObject}");
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        DiagnosticsService.Log(e.Exception, "Unobserved task exception.");
        e.SetObserved();
    }
}
