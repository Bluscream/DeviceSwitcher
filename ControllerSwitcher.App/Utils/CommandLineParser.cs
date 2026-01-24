namespace ControllerSwitcher.App.Utils;

/// <summary>
/// Parses command-line arguments for the application
/// </summary>
public class CommandLineOptions
{
    public bool Persist { get; set; }
    public bool NotifyAdded { get; set; }
    public bool NotifyRemoved { get; set; }
}

/// <summary>
/// Command-line argument parser
/// </summary>
public static class CommandLineParser
{
    /// <summary>
    /// Parses command-line arguments and returns options
    /// </summary>
    public static CommandLineOptions Parse(string[] args)
    {
        var options = new CommandLineOptions();

        // Simple argument parsing
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--persist" || args[i] == "-p")
            {
                options.Persist = true;
            }
            else if (args[i] == "--notify-added")
            {
                options.NotifyAdded = true;
            }
            else if (args[i] == "--notify-removed")
            {
                options.NotifyRemoved = true;
            }
        }

        return options;
    }
}
