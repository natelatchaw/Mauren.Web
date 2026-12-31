using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Threading;
using System;
using Mauren.Discord.Application.Abstractions;
using Mauren.Discord.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Mauren.Discord.Infrastructure.Configuration;

/// <inheritdoc/>
///
/// <remarks>
/// <para>
/// This implementation synchronizes concurrent updates using a
/// <see cref="SemaphoreSlim"/> to ensure thread-safe operations
/// when reading or writing options.
/// </para>
///
/// <para>
/// Persistence is handled via JSON serialization directly to disk.
/// File writes utilize a temporary file exchange pattern to prevent
/// configuration file corruption in the event of an unhandled exception
/// or abrupt shutdown.
/// </para>
/// </remarks>
///
/// <typeparam name="TOptions">
/// <inheritdoc/>
/// </typeparam>
internal class OptionsProvider<TOptions> : IOptionsProvider<TOptions>
{
    /// <summary>
    /// The <see cref="ILogger{TCategoryName}"/> used to record operation logs.
    /// </summary>
    private readonly ILogger<OptionsProvider<TOptions>> _logger;

    /// <summary>
    /// The keyed <see cref="FileProviderKeys.Config"/> <see cref="IFileProvider"/> used to read and persist options.
    /// </summary>
    private readonly IFileProvider _fileProvider;

    /// <summary>
    /// The <see cref="IOptionsMonitor{TOptions}"/> used to observe current
    /// option states.
    /// </summary>
    private readonly IOptionsMonitor<TOptions> _optionsMonitor;

    /// <summary>
    /// A <see cref="JsonSerializerOptions"/> instance providing options
    /// for serializing the underlying JSON file.
    /// </summary>
    private readonly JsonSerializerOptions? _serializerOptions;

    /// <summary>
    /// A <see cref="SemaphoreSlim"/> for synchronizing file writes and
    /// state updates.
    /// </summary>
    private readonly SemaphoreSlim _semaphore;

    /// <summary>
    /// Initializes a new instance of the <see cref="OptionsProvider{TOptions}"/>
    /// <see langword="class"/>.
    /// </summary>
    ///
    /// <param name="logger">
    /// The <see cref="ILogger{TCategoryName}"/> used to record operation logs.
    /// </param>
    ///
    /// <param name="fileProvider">
    /// The keyed <see cref="FileProviderKeys.Config"/> <see cref="IFileProvider"/> used to locate and persist the options file.
    /// </param>
    ///
    /// <param name="optionsMonitor">
    /// The <see cref="IOptionsMonitor{TOptions}"/> used to observe current
    /// option states.
    /// </param>
    ///
    /// <param name="path">
    /// The file path to the JSON storage file.
    /// </param>
    public OptionsProvider(ILogger<OptionsProvider<TOptions>> logger,
        [FromKeyedServices(FileProviderKeys.Config)] IFileProvider fileProvider,
        IOptionsMonitor<TOptions> optionsMonitor, String path)
    {
        _logger = logger;
        _fileProvider = fileProvider;
        _optionsMonitor = optionsMonitor;
        _semaphore = new SemaphoreSlim(1, 1);

        Path = path;
    }

    /// <summary>
    /// Gets the file path of the underlying JSON file where options
    /// are persisted.
    /// </summary>
    public String Path { get; private set; }

    /// <inheritdoc/>
    TOptions IOptionsProvider<TOptions>.Current => _optionsMonitor.CurrentValue;

    /// <inheritdoc/>
    async Task IOptionsProvider<TOptions>.UpdateAsync(Action<TOptions> configureOptions, CancellationToken cancellationToken)
    {
        // Wait for the semaphore
        await _semaphore
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        // Try to update the options instance and save the modified data
        try
        {
            // Get the current value
            TOptions current = _optionsMonitor.CurrentValue;

            // Clone before mutating
            String serialized = JsonSerializer.Serialize(current, _serializerOptions);
            TOptions? candidate = JsonSerializer.Deserialize<TOptions>(serialized, _serializerOptions);
            if (candidate is null)
            {
                throw new InvalidOperationException($"Failed to clone {typeof(TOptions).Name} before update");
            }

            // Apply the action to the cloned candidate value
            configureOptions.Invoke(candidate);

            // Save the modified instance to disk
            await SaveChangesInternalAsync(candidate, cancellationToken)
                .ConfigureAwait(false);

            // Apply the modified instance to CurrentValue
            configureOptions.Invoke(current);
        }
        finally
        {
            // Release the semaphore
            _semaphore.Release();
        }
    }

    /// <inheritdoc/>
    async Task IOptionsProvider<TOptions>.SaveChangesAsync(CancellationToken cancellationToken)
    {
        // Wait for the semaphore
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        // Try to save the options instance
        try
        {
            // Save the current value to disk
            await SaveChangesInternalAsync(_optionsMonitor.CurrentValue, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Release the semaphore
            _semaphore.Release();
        }
    }

    /// <inheritdoc/>
    IDisposable IObservable<TOptions>.Subscribe(IObserver<TOptions> observer)
    {
        // Subscribe to monitor changes and push to observer
        IDisposable? disposable = _optionsMonitor.OnChange((TOptions newValue) =>
        {
            try
            {
                observer.OnNext(newValue);
            }
            catch (Exception exception)
            {
                observer.OnError(exception);
            }
        });

        // Return the disposable
        return disposable switch
        {
            not null => disposable,
            null => throw new InvalidOperationException("Could not get disposable"),
        };
    }

    /// <summary>
    /// Saves the <paramref name="value"/> to the underlying storage provider.
    /// </summary>
    ///
    /// <param name="value">
    /// The value to persist to disk.
    /// </param>
    ///
    /// <param name="cancellationToken">
    /// A <see cref="CancellationToken"/> to observe while waiting for the task to complete.
    /// </param>
    ///
    /// <returns>
    /// A <see cref="Task"/> that represents the asynchronous save operation.
    /// </returns>
    ///
    /// <exception cref="InvalidOperationException"></exception>
    async Task SaveChangesInternalAsync(TOptions value, CancellationToken cancellationToken)
    {
        // Get the configuration file at the path
        IFileInfo fileInfo = _fileProvider.GetFileInfo(Path);

        // Get the physical path of the configuration file
        String physicalPath = fileInfo.PhysicalPath switch
        {
            // If the physical path is not null
            { } path => path,
            // If the physical path is null, throw InvalidOperationException
            null => throw new InvalidOperationException(
                "The configuration file does not have a physical path on disk. It may be embedded, virtual, or missing."),
        };

        // Get the name of the directory of the physical path
        String? directory = System.IO.Path.GetDirectoryName(physicalPath);
        if (!String.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Get a path to a temporary file
        String temporaryPath = String.Join('.', physicalPath, "tmp");

        // Open a file stream for the configuration file
        await using (FileStream stream = new(temporaryPath, FileMode.Create, FileAccess.Write))
        {
            // Serialize the current value
            await JsonSerializer
                .SerializeAsync(stream, value, _serializerOptions, cancellationToken)
                .ConfigureAwait(false);

            // Flush the file stream
            await stream
                .FlushAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        // Overwrite the physical path with the temporary path atomically
        File.Move(temporaryPath, physicalPath, overwrite: true);
    }
}