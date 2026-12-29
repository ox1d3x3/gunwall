namespace GunWall;

/// <summary>
/// The entry point (0.99.277). The one WPF generates loads the theme and WPF-UI before the command
/// line is looked at: 0.2 s of every start of the service, during which nothing is filtered yet,
/// and a fault in there would have stopped the service and --unblock as well as the window.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        App.RunWithoutWindow(args);
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
