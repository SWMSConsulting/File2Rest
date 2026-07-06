namespace FileWatcherService.Services;

/// <summary>
/// Simple logging interface for console output.
/// </summary>
public interface ILogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message);
    void Debug(string message);
}

/// <summary>
/// Console-based logger implementation.
/// </summary>
public class ConsoleLogger : ILogger
{
    private readonly bool _verbose;

    public ConsoleLogger(bool verbose = false)
    {
        _verbose = verbose;
    }

    public void Info(string message)
    {
        WriteLine("[INFO]", message, ConsoleColor.Green);
    }

    public void Warn(string message)
    {
        WriteLine("[WARN]", message, ConsoleColor.Yellow);
    }

    public void Error(string message)
    {
        WriteLine("[ERROR]", message, ConsoleColor.Red);
    }

    public void Debug(string message)
    {
        if (_verbose)
            WriteLine("[DEBUG]", message, ConsoleColor.Gray);
    }

    private static void WriteLine(string prefix, string message, ConsoleColor color)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        var originalColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine($"{timestamp} {prefix} {message}");
        Console.ForegroundColor = originalColor;
    }
}