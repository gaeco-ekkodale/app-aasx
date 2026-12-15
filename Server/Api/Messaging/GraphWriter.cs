// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Text;
using Gaeco.Aasx.Api.Options;
using Confluent.Kafka;
using Gaeco.Graph.Contracts;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Messaging;

public interface IGraphWriter
{
    /// <summary>
    /// Creates the producer and initializes its transactions, unless that is done already. This aborts
    /// a transaction a crashed instance left open, which would hold back the inbox.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes <paramref name="events"/> into the app's inbox as one change batch (<c>Mode: Changes</c>)
    /// in one Kafka transaction: the events in the order given, then <c>BatchCompleted</c>.
    /// </summary>
    /// <returns>The id of the batch; null when there was nothing to send.</returns>
    /// <exception cref="BatchOutcomeUnknownException">The commit was requested and not confirmed.</exception>
    Task<string?> SendChangesAsync(Guid useCaseId, IReadOnlyList<InboxEvent> events, string? actor,
        CancellationToken cancellationToken = default);
}

/// <summary>The commit of a batch was requested, and neither it nor the abort was confirmed.</summary>
public sealed class BatchOutcomeUnknownException(string message, Exception inner) : Exception(message, inner);

/// <summary>
/// Writes into <c>ekkodale.gaeco.graph.inbox.&lt;app&gt;</c> with the CloudEvents headers of the
/// contract, as the app's client (<c>ce_source</c>), with the fixed transactional id
/// <c>app-aasx.checkin</c>. One batch at a time.
/// </summary>
public sealed class GraphWriter : IGraphWriter, IDisposable
{
    public const string TransactionalIdPurpose = "checkin";

    private const int MaxCommitAttempts = 5;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly ProducerConfig _config;
    private readonly Func<ProducerConfig, IProducer<string, byte[]>> _build;
    private readonly string _clientId;
    private readonly string _module;
    private readonly ILogger<GraphWriter> _logger;
    private readonly KafkaConnectionLog _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IProducer<string, byte[]>? _producer;

    public GraphWriter(IOptions<KafkaOptions> kafka, IOptions<AppClientOptions> client, ILogger<GraphWriter> logger)
        : this(ConfigFor(kafka.Value, client.Value), client.Value, logger)
    {
    }

    internal GraphWriter(ProducerConfig config, AppClientOptions client, ILogger<GraphWriter> logger,
        Func<ProducerConfig, IProducer<string, byte[]>>? build = null)
    {
        _config = config;
        _clientId = client.ClientId ?? string.Empty;
        _module = client.Module;
        _logger = logger;
        _connection = new KafkaConnectionLog(logger, config.TransactionalId ?? $"{_clientId} graph writer");
        _build = build ?? (settings => new ProducerBuilder<string, byte[]>(settings)
            .SetLogHandler(_connection.OnLog)
            .SetErrorHandler(_connection.OnError)
            .Build());
        Topic = GraphTopics.Inbox(_module);
    }

    /// <summary>The app's inbox. The platform creates it; the producer never does.</summary>
    public string Topic { get; }

    internal static ProducerConfig ConfigFor(KafkaOptions kafka, AppClientOptions client)
    {
        var config = new ProducerConfig
        {
            BootstrapServers = kafka.Address,
            TransactionalId = client.Purpose(TransactionalIdPurpose),
            AllowAutoCreateTopics = false,
            CompressionType = CompressionType.Zstd,
            // A check-in is a handful of small messages.
            QueueBufferingMaxKbytes = 4 * 1024,
        };
        kafka.ApplyLogin(config, client);
        return config;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await Task.Run(Producer, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string?> SendChangesAsync(Guid useCaseId, IReadOnlyList<InboxEvent> events, string? actor,
        CancellationToken cancellationToken = default)
    {
        if (events.Count == 0)
            return null;

        var batchId = Guid.NewGuid().ToString("D");
        var batch = Batch(useCaseId, batchId, events, actor);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var producer = await Task.Run(Producer, cancellationToken);
            try
            {
                producer.BeginTransaction();
            }
            catch (KafkaException)
            {
                Drop(producer);
                throw;
            }

            try
            {
                // In order and one after the other: a relation must not overtake the node it starts at.
                foreach (var inboxEvent in batch)
                    await producer.ProduceAsync(Topic, Message(inboxEvent), cancellationToken);
                _connection.Reachable();
            }
            catch (Exception exception)
            {
                await AbortAsync(producer, exception);
                throw;
            }

            await CommitAsync(producer, batchId);
            _logger.LogInformation("Sent batch {BatchId} with {Count} change(s) for use case {UseCaseId} to {Topic}.",
                batchId, events.Count, useCaseId, Topic);
            return batchId;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The messages of one change batch: every event with the batch id, the use case and the actor,
    /// then <c>BatchCompleted</c>.
    /// </summary>
    internal static IReadOnlyList<InboxEvent> Batch(Guid useCaseId, string batchId, IEnumerable<InboxEvent> events, string? actor) =>
    [
        .. events.Select(e => e with { UseCaseId = useCaseId, BatchId = batchId, Actor = actor }),
        new BatchCompleted { UseCaseId = useCaseId, BatchId = batchId, Actor = actor, Mode = BatchMode.Changes },
    ];

    private IProducer<string, byte[]> Producer()
    {
        if (_producer is { } producer)
            return producer;

        producer = _build(_config);
        try
        {
            producer.InitTransactions(RequestTimeout);
            _connection.Reachable();
        }
        catch
        {
            producer.Dispose();
            throw;
        }

        _logger.LogInformation("Graph writer {TransactionalId} is ready for {Topic}.", _config.TransactionalId, Topic);
        return _producer = producer;
    }

    private async Task CommitAsync(IProducer<string, byte[]> producer, string batchId)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await Task.Run(() => producer.CommitTransaction(RequestTimeout), CancellationToken.None);
                _connection.Reachable();
                return;
            }
            catch (KafkaRetriableException exception) when (attempt < MaxCommitAttempts)
            {
                _logger.LogWarning(exception, "Committing batch {BatchId} failed for now (attempt {Attempt}); requesting it again.",
                    batchId, attempt);
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
            }
            catch (KafkaException exception) when (exception is KafkaTxnRequiresAbortException
                                                   || (exception is not KafkaRetriableException && !exception.Error.IsFatal))
            {
                if (await TryAbortAsync(producer) is not { } abortFailure)
                    throw;
                Drop(producer);
                throw new BatchOutcomeUnknownException(
                    $"Committing batch {batchId} failed ({exception.Message}), and so did aborting ({abortFailure.Message}).", abortFailure);
            }
            catch (Exception exception)
            {
                Drop(producer);
                throw new BatchOutcomeUnknownException($"Committing batch {batchId} was not confirmed: {exception.Message}", exception);
            }
        }
    }

    private async Task AbortAsync(IProducer<string, byte[]> producer, Exception cause)
    {
        if (cause is not KafkaException { Error.IsFatal: true } && await TryAbortAsync(producer) is null)
            return;
        Drop(producer);
    }

    private async Task<KafkaException?> TryAbortAsync(IProducer<string, byte[]> producer)
    {
        try
        {
            await Task.Run(() => producer.AbortTransaction(RequestTimeout), CancellationToken.None);
            return null;
        }
        catch (KafkaException exception)
        {
            _logger.LogWarning(exception, "Aborting the batch failed; the next batch starts a new producer.");
            return exception;
        }
    }

    private void Drop(IProducer<string, byte[]> producer)
    {
        _producer = null;
        producer.Dispose();
    }

    private Message<string, byte[]> Message(InboxEvent inboxEvent)
    {
        var headers = new Headers();
        foreach (var (name, value) in GraphHeaders.Create(GraphEventTypes.Of(inboxEvent), _clientId))
            headers.Add(name, Encoding.UTF8.GetBytes(value));

        return new Message<string, byte[]>
        {
            Key = GraphKeys.ForInbox(_module, inboxEvent),
            Value = GraphJson.SerializeToUtf8Bytes(inboxEvent),
            Headers = headers,
        };
    }

    public void Dispose()
    {
        _producer?.Dispose();
        _producer = null;
    }
}

/// <summary>Initializes the writer at start, so a transaction a crashed instance left open is aborted at once.</summary>
public sealed class GraphWriterStart(IGraphWriter writer, ILogger<GraphWriterStart> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await writer.InitializeAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Initializing the graph writer failed; trying again in {Delay}.", RetryDelay);
            }

            try
            {
                await Task.Delay(RetryDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
