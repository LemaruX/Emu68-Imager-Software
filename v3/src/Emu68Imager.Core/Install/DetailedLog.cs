// The "Detailed log" option: what the disk-writing library (Hst.Imager) says about each step, kept in
// a second file beside the normal log ("<same time>_Emu68ImagerHSTLog.txt"), as the current imager's
// HSTDetailedLog option does. It is off unless asked for, and only lasts for one write.
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emu68Imager.Core.Install;

/// <summary>Where the disk-writing library's messages go. Nowhere, until a write turns the detailed log on.</summary>
public static class HstLogging
{
    private static ILoggerFactory _factory = NullLoggerFactory.Instance;

    public static ILoggerFactory Factory => _factory;

    /// <summary>Sends the library's messages to <paramref name="path"/> until the returned object is disposed.</summary>
    /// <returns>Null, with nothing changed, when the file can't be made: a missing detailed log mustn't stop a write.</returns>
    public static IDisposable? WriteTo(string path)
    {
        var provider = DetailedLogFile.Create(path);
        if (provider is null)
            return null;
        var factory = new OneFileFactory(provider);
        _factory = factory;
        return new Stopper(factory);
    }

    private sealed class Stopper(ILoggerFactory factory) : IDisposable
    {
        public void Dispose()
        {
            if (ReferenceEquals(_factory, factory))
                _factory = NullLoggerFactory.Instance;
            factory.Dispose();
        }
    }
}

// The library asks a factory for a logger for each command; they all write to the one file.
// (The full LoggerFactory is in a package the imager doesn't otherwise need.)
internal sealed class OneFileFactory(ILoggerProvider provider) : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName) => provider.CreateLogger(categoryName);

    public void AddProvider(ILoggerProvider newProvider)
    {
    }

    public void Dispose() => provider.Dispose();
}

/// <summary>A log file the library writes its messages to, one line each. Safe from any thread.</summary>
public sealed class DetailedLogFile : ILoggerProvider
{
    private readonly object _gate = new();
    private readonly StreamWriter _file;

    private DetailedLogFile(StreamWriter file) => _file = file;

    /// <summary>Starts the file, or returns null when it can't be made.</summary>
    public static DetailedLogFile? Create(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var file = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete),
                new UTF8Encoding(false)) { AutoFlush = true };
            file.WriteLine("Emu68 Imager Log - HST Detailed Log");
            file.WriteLine();
            file.WriteLine($"Log created at: {DateTime.Now:HH:mm:ss}");
            file.WriteLine();
            return new DetailedLogFile(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public ILogger CreateLogger(string categoryName) => new Writer(this, categoryName);

    private void Add(string line)
    {
        lock (_gate)
        {
            try
            {
                _file.WriteLine(line);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
            _file.Dispose();
    }

    private sealed class Writer(DetailedLogFile log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            var line = $"{DateTime.Now:HH:mm:ss.fff} [{logLevel}] {category}: {formatter(state, exception)}";
            log.Add(exception is null ? line : $"{line}{Environment.NewLine}{exception}");
        }
    }
}
